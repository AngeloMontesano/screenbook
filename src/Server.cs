using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;

namespace Screenbook
{
    public sealed class Server
    {
        static readonly Dictionary<string, string> Mime = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".html", "text/html; charset=utf-8" }, { ".css", "text/css; charset=utf-8" },
            { ".js", "text/javascript; charset=utf-8" }, { ".svg", "image/svg+xml" },
            { ".png", "image/png" }, { ".jpg", "image/jpeg" }, { ".jpeg", "image/jpeg" },
            { ".gif", "image/gif" }, { ".bmp", "image/bmp" }, { ".webp", "image/webp" },
            { ".tif", "image/tiff" }, { ".tiff", "image/tiff" }, { ".ico", "image/x-icon" }
        };

        readonly App app;
        HttpListener listener;
        byte[] favicon;

        public int Port { get; private set; }
        public string Token { get; private set; }
        public string BaseUrl { get { return "http://localhost:" + Port + "/"; } }

        public Server(App app)
        {
            this.app = app;
            Token = Guid.NewGuid().ToString("N");
        }

        static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        // The probed port can be taken by someone else before we bind it, so try a few.
        public void Start()
        {
            for (int attempt = 1; ; attempt++)
            {
                var probe = new TcpListener(IPAddress.Loopback, 0);
                probe.Start();
                Port = ((IPEndPoint)probe.LocalEndpoint).Port;
                probe.Stop();

                listener = new HttpListener();
                listener.Prefixes.Add(BaseUrl);
                try { listener.Start(); break; }
                catch (HttpListenerException)
                {
                    listener.Close();
                    if (attempt >= 5) throw;
                }
            }
            new Thread(Loop) { IsBackground = true, Name = "HTTP" }.Start();
        }

        public void Stop()
        {
            try { listener.Stop(); listener.Close(); } catch { }
        }

        void Loop()
        {
            while (listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = listener.GetContext(); }
                catch (Exception ex)
                {
                    if (!listener.IsListening) break; // stopped on exit
                    Errors.Log(ex, "HTTP accept");
                    Thread.Sleep(100);
                    continue;
                }
                ThreadPool.QueueUserWorkItem(Handle, ctx);
            }
        }

        void Handle(object state)
        {
            var ctx = (HttpListenerContext)state;
            try { Route(ctx); }
            catch (Exception ex)
            {
                try { SendText(ctx, 500, Errors.Message(ex), "text/plain; charset=utf-8"); } catch { }
            }
        }

        void Route(HttpListenerContext ctx)
        {
            string path = ctx.Request.Url.AbsolutePath;
            bool isPrivate = path.StartsWith("/api/") || path.StartsWith("/thumb/") || path.StartsWith("/image/") || path.StartsWith("/original/");
            if (isPrivate)
            {
                string given = ctx.Request.Headers["X-Token"] ?? ctx.Request.QueryString["t"];
                if (!ctx.Request.IsLocal || !FixedTimeEquals(given, Token))
                {
                    SendText(ctx, 403, "Forbidden", "text/plain");
                    return;
                }
            }

            if (path.StartsWith("/api/"))
            {
                Api(ctx, path.Substring(5));
                return;
            }
            if (path.StartsWith("/thumb/"))
            {
                var shot = app.Library.Find(Uri.UnescapeDataString(path.Substring(7)));
                SendFile(ctx, shot == null ? null : app.Library.ThumbnailFile(shot), "max-age=300");
                return;
            }
            if (path.StartsWith("/original/"))
            {
                var shot = app.Library.Find(Uri.UnescapeDataString(path.Substring(10)));
                SendFile(ctx, shot == null ? null : app.Edits.OriginalOrCurrent(shot), "no-store");
                return;
            }
            if (path.StartsWith("/image/"))
            {
                var shot = app.Library.Find(Uri.UnescapeDataString(path.Substring(7)));
                SendFile(ctx, shot == null ? null : shot.FilePath, "no-cache");
                return;
            }

            if (path == "/favicon.ico")
            {
                if (favicon == null) favicon = AppIcon.CreateIco();
                SendBytes(ctx, 200, favicon, "image/x-icon", "max-age=86400");
                return;
            }

            if (path == "/") path = "/index.html";
            if (path == "/index.html")
            {
                // The page reads its language from the lang attribute before anything is drawn.
                string html = ReadResource("index.html");
                if (html != null)
                {
                    SendText(ctx, 200, html.Replace("<html lang=\"de\">", "<html lang=\"" + L.Code + "\">"), "text/html; charset=utf-8");
                    return;
                }
            }
            SendResource(ctx, path.TrimStart('/'));
        }

        void Api(HttpListenerContext ctx, string command)
        {
            if (command == "edit_image")
            {
                // Rendered PNG from the editor, sent as raw bytes.
                byte[] png;
                using (var ms = new MemoryStream())
                {
                    ctx.Request.InputStream.CopyTo(ms);
                    png = ms.ToArray();
                }
                app.Edits.SaveImage(RequireFile(ctx.Request.QueryString["id"]), png);
                SendJson(ctx, null);
                return;
            }
            if (command == "combine_save")
            {
                byte[] png;
                using (var ms = new MemoryStream())
                {
                    ctx.Request.InputStream.CopyTo(ms);
                    png = ms.ToArray();
                }
                int count;
                int.TryParse(ctx.Request.QueryString["count"], out count);
                string id = app.Capture.SaveComposite(png, ctx.Request.QueryString["title"], count);
                SendJson(ctx, new Dictionary<string, object> { { "id", id } });
                return;
            }

            string body;
            using (var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8)) body = reader.ReadToEnd();
            var args = (string.IsNullOrWhiteSpace(body) ? null : Json.Parse(body)) as Dictionary<string, object>
                ?? new Dictionary<string, object>();

            switch (command)
            {
                case "library":
                    SendJson(ctx, app.LibraryPayload());
                    return;
                case "ocr_index":
                    SendJson(ctx, app.OcrIndex.Snapshot());
                    return;
                case "state":
                    SendJson(ctx, app.StatePayload());
                    return;
                case "run_ocr":
                {
                    var shot = RequireFile(args);
                    string text = app.Ocr.Recognize(shot.FilePath);
                    app.OcrIndex.Set(shot.Id, text, app.Ocr.Language);
                    app.OcrWorker.ForgetFailure(shot.Id);
                    SendJson(ctx, text);
                    return;
                }
                case "ocr_all":
                    app.OcrWorker.RunAll();
                    SendJson(ctx, null);
                    return;
                case "ocr_stop":
                    app.OcrWorker.StopRun();
                    SendJson(ctx, null);
                    return;
                case "open_file":
                {
                    var shot = RequireFile(args);
                    Process.Start(new ProcessStartInfo(shot.FilePath) { UseShellExecute = true });
                    SendJson(ctx, null);
                    return;
                }
                case "open_in_explorer":
                {
                    var shot = RequireFile(args);
                    Process.Start("explorer.exe", "/select,\"" + shot.FilePath + "\"");
                    SendJson(ctx, null);
                    return;
                }
                case "ui_get":
                    SendJson(ctx, app.UiPrefs.Snapshot());
                    return;
                case "ui_set":
                    app.UiPrefs.Merge(args);
                    SendJson(ctx, null);
                    return;
                case "settings_get":
                    SendJson(ctx, app.SettingsPayload());
                    return;
                case "settings_save":
                    app.SaveSettings(body);
                    SendJson(ctx, null);
                    return;
                case "pick_folder":
                    SendJson(ctx, app.PickFolder(Json.Str(args, "initial")));
                    return;
                case "ocr_words":
                {
                    // The editor works on the original, so recognize that one.
                    var shot = RequireFile(args);
                    var lines = app.Ocr.RecognizeLines(app.Edits.OriginalOrCurrent(shot));
                    var payload = new List<object>();
                    foreach (var line in lines)
                    {
                        var words = new List<object>();
                        foreach (var w in line.Words)
                            words.Add(new Dictionary<string, object>
                            {
                                { "t", w.Text }, { "x", Math.Round(w.X, 1) }, { "y", Math.Round(w.Y, 1) },
                                { "w", Math.Round(w.W, 1) }, { "h", Math.Round(w.H, 1) }
                            });
                        payload.Add(new Dictionary<string, object> { { "text", line.Text }, { "words", words } });
                    }
                    SendJson(ctx, payload);
                    return;
                }
                case "cleanup_preview":
                {
                    var list = app.Cleanup.Candidates();
                    SendJson(ctx, new Dictionary<string, object>
                    {
                        { "count", list.Count }, { "bytes", list.Sum(s => s.FileSizeBytes) }
                    });
                    return;
                }
                case "about":
                    SendJson(ctx, app.AboutPayload());
                    return;
                case "duplicates":
                    SendJson(ctx, app.Duplicates.Find(Json.Str(args, "similar") == "True"));
                    return;
                case "cleanup_run":
                    SendJson(ctx, new Dictionary<string, object> { { "moved", app.Cleanup.Run() } });
                    return;
                case "fav_set":
                    app.Notes.SetFavorite(KnownIds(args), Json.Str(args, "fav") == "True");
                    SendJson(ctx, null);
                    return;
                case "tags_set":
                    app.Notes.SetTags(RequireFile(args).Id, Strings(Json.Get(args, "tags")));
                    SendJson(ctx, null);
                    return;
                case "tags_add":
                    app.Notes.AddTag(KnownIds(args), Json.Str(args, "tag"));
                    SendJson(ctx, null);
                    return;
                case "export_guide":
                {
                    var steps = new List<GuideStep>();
                    foreach (object raw in (Json.Get(args, "steps") as System.Collections.IEnumerable) ?? new object[0])
                    {
                        var step = raw as Dictionary<string, object>;
                        if (step == null) continue;
                        var shot = RequireFile(Json.Str(step, "id"));
                        string text = Json.Str(step, "text");
                        if (text.Trim() != app.Notes.Get(shot.Id)) app.Notes.Set(shot.Id, text);
                        steps.Add(new GuideStep { ImagePath = shot.FilePath, Text = text });
                    }
                    string file = GuideExporter.Export(Json.Str(args, "title"), Json.Str(args, "format"), steps);
                    Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
                    SendJson(ctx, new Dictionary<string, object> { { "path", file } });
                    return;
                }
                case "mail":
                {
                    var files = new List<string>();
                    foreach (string id in KnownIds(args)) files.Add(RequireFile(id).FilePath);
                    if (files.Count == 0) throw new ArgumentException(L.T("Keine Screenshots ausgewählt"));
                    string subject = Json.Str(args, "subject");
                    app.OnUi(() => OutlookMail.Compose(subject, files));
                    SendJson(ctx, null);
                    return;
                }
                case "pin":
                {
                    var shot = RequireFile(args);
                    app.OnUi(() => new PinWindow(shot.FilePath, shot.Title ?? "", shot.Id).Show());
                    SendJson(ctx, null);
                    return;
                }
                case "copy_image":
                {
                    var shot = RequireFile(args);
                    app.CopyFileToClipboard(shot.FilePath, shot.Id);
                    SendJson(ctx, null);
                    return;
                }
                case "effects_set":
                    app.SetEffects(new EffectSettings
                    {
                        Shadow = Json.Str(args, "shadow") == "True",
                        ShadowStyle = Json.Str(args, "shadowStyle"),
                        Rounded = Json.Str(args, "rounded") == "True",
                        Border = Json.Str(args, "border") == "True",
                        Torn = Json.Str(args, "torn") == "True"
                    });
                    SendJson(ctx, null);
                    return;
                case "note_set":
                {
                    string id = Json.Str(args, "id");
                    if (app.Library.Find(id) == null) throw new ArgumentException(L.T("Unbekannter Screenshot"));
                    app.Notes.Set(id, Json.Str(args, "text"));
                    SendJson(ctx, null);
                    return;
                }
                case "edit_load":
                {
                    var shot = RequireFile(args);
                    SendJson(ctx, new Dictionary<string, object>
                    {
                        { "doc", app.Edits.LoadDoc(shot.Id) }, { "edited", app.Edits.IsEdited(shot.Id) }
                    });
                    return;
                }
                case "edit_doc":
                    app.Edits.SaveDoc(RequireFile(args).Id, Json.Str(args, "doc"));
                    SendJson(ctx, null);
                    return;
                case "edit_restore":
                    app.Edits.Restore(RequireFile(args));
                    SendJson(ctx, null);
                    return;
                case "delete":
                    SendJson(ctx, DeleteShots(Json.Get(args, "ids") as System.Collections.IEnumerable));
                    return;
                case "hotkeys_suspend":
                    app.SuspendHotkeys(Json.Str(args, "on") == "True");
                    SendJson(ctx, null);
                    return;
                case "capture":
                    app.StartCapture(Json.Str(args, "mode"), true);
                    SendJson(ctx, null);
                    return;
                case "backup_list":
                    SendJson(ctx, new Dictionary<string, object>
                    {
                        { "backups", app.Backup.List() }, { "lastError", app.Backup.LastError }
                    });
                    return;
                case "backup_now":
                    SendJson(ctx, app.Backup.Create("manual"));
                    return;
                case "backup_restore":
                    app.Backup.Restore(Json.Str(args, "name"));
                    SendJson(ctx, null);
                    return;
                case "backup_open_folder":
                {
                    string folder;
                    lock (app.Settings) folder = app.Settings.BackupFolder;
                    Directory.CreateDirectory(folder);
                    Process.Start("explorer.exe", "\"" + folder + "\"");
                    SendJson(ctx, null);
                    return;
                }
                case "rescan":
                    app.Library.RequestScan(0);
                    SendJson(ctx, null);
                    return;
                case "update_check":
                    SendJson(ctx, app.UpdatePayload(Json.Str(args, "now") == "True"));
                    return;
                case "update_install":
                    // Returns once the new exe is in place; the app then restarts and this page loses its connection.
                    app.InstallUpdate();
                    SendJson(ctx, null);
                    return;
                case "open_startup_settings":
                    Autostart.OpenWindowsSettings();
                    SendJson(ctx, null);
                    return;
                case "open_release_page":
                    UpdateCheck.OpenPage(UpdateCheck.ReleasesPage);
                    SendJson(ctx, null);
                    return;
                case "show_window":
                    app.ShowWindow(null);
                    SendJson(ctx, null);
                    return;
                default:
                    SendText(ctx, 404, "Unknown command", "text/plain");
                    return;
            }
        }

        // Moves the files to the recycle bin, so a mistake can be undone there.
        object DeleteShots(System.Collections.IEnumerable ids)
        {
            var deleted = new List<string>();
            var failed = new List<string>();
            if (ids != null)
            {
                foreach (object raw in ids)
                {
                    string id = Convert.ToString(raw);
                    var shot = app.Library.Find(id);
                    if (shot == null || string.IsNullOrEmpty(shot.FilePath) || !File.Exists(shot.FilePath))
                    {
                        failed.Add((shot == null ? id : Path.GetFileName(shot.FilePath)) + L.T(": Datei nicht gefunden"));
                        continue;
                    }
                    if (!HasRecycleBin(shot.FilePath))
                    {
                        // Windows would delete these permanently without asking; leave that decision to the user.
                        failed.Add(Path.GetFileName(shot.FilePath) + L.T(": liegt auf einem Netz- oder Wechsellaufwerk ohne Papierkorb, bitte im Explorer löschen"));
                        continue;
                    }
                    try
                    {
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(shot.FilePath,
                            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                        deleted.Add(id);
                        // The saved original may show what the user blurred out: it goes too, with notes and OCR text.
                        try { app.Edits.Forget(id); } catch (Exception ex) { Errors.Log(ex, "Forgetting edits of " + id); }
                        app.OcrIndex.Remove(id);
                    }
                    catch (Exception ex)
                    {
                        failed.Add(Path.GetFileName(shot.FilePath) + ": " + Errors.Message(ex));
                    }
                }
            }
            if (deleted.Count > 0) app.Notes.Remove(deleted);
            app.Library.RequestScan(0);
            return new Dictionary<string, object> { { "deleted", deleted }, { "failed", failed } };
        }

        // Only local fixed disks have a recycle bin; on network shares and USB sticks "delete" is final.
        static bool HasRecycleBin(string path)
        {
            try
            {
                string full = Path.GetFullPath(path);
                if (full.StartsWith(@"\\")) return false;
                return new DriveInfo(Path.GetPathRoot(full)).DriveType == DriveType.Fixed;
            }
            catch { return false; }
        }

        static List<string> Strings(object value)
        {
            var list = new List<string>();
            var items = value as System.Collections.IEnumerable;
            if (items == null || value is string) return list;
            foreach (object o in items) list.Add(Convert.ToString(o));
            return list;
        }

        List<string> KnownIds(Dictionary<string, object> args)
        {
            var ids = Strings(Json.Get(args, "ids"));
            ids.RemoveAll(id => app.Library.Find(id) == null);
            return ids;
        }

        Shot RequireFile(Dictionary<string, object> args)
        {
            return RequireFile(Json.Str(args, "id"));
        }

        Shot RequireFile(string id)
        {
            var shot = app.Library.Find(id);
            if (shot == null) throw new ArgumentException(L.T("Unbekannter Screenshot"));
            if (string.IsNullOrEmpty(shot.FilePath) || !File.Exists(shot.FilePath))
                throw new FileNotFoundException(L.T("Bilddatei nicht gefunden: ") + shot.FilePath);
            return shot;
        }

        static void SendJson(HttpListenerContext ctx, object value)
        {
            SendText(ctx, 200, Json.Serialize(value), "application/json; charset=utf-8");
        }

        static void SendText(HttpListenerContext ctx, int status, string text, string type)
        {
            SendBytes(ctx, status, new UTF8Encoding(false).GetBytes(text), type, "no-store");
        }

        static void SendBytes(HttpListenerContext ctx, int status, byte[] bytes, string type, string cache)
        {
            var res = ctx.Response;
            res.StatusCode = status;
            res.ContentType = type;
            res.Headers["Cache-Control"] = cache;
            // Defence in depth: the page loads nothing from outside, so forbid it outright.
            res.Headers["X-Content-Type-Options"] = "nosniff";
            res.Headers["Referrer-Policy"] = "no-referrer";
            res.Headers["Content-Security-Policy"] = "default-src 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'; " +
                "connect-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
            res.ContentLength64 = bytes.Length;
            res.OutputStream.Write(bytes, 0, bytes.Length);
            res.OutputStream.Close();
        }

        static void SendFile(HttpListenerContext ctx, string path, string cache)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                SendText(ctx, 404, "Not found", "text/plain");
                return;
            }
            byte[] bytes;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                bytes = new byte[fs.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = fs.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
            }
            SendBytes(ctx, 200, bytes, MimeFor(path), cache);
        }

        static string ReadResource(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("web/" + name))
            {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream, Encoding.UTF8)) return reader.ReadToEnd();
            }
        }

        static void SendResource(HttpListenerContext ctx, string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("web/" + name))
            {
                if (stream == null)
                {
                    SendText(ctx, 404, "Not found", "text/plain");
                    return;
                }
                using (var ms = new MemoryStream())
                {
                    stream.CopyTo(ms);
                    SendBytes(ctx, 200, ms.ToArray(), MimeFor(name), "no-store");
                }
            }
        }

        static string MimeFor(string path)
        {
            string type;
            return Mime.TryGetValue(Path.GetExtension(path), out type) ? type : "application/octet-stream";
        }
    }
}
