using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;

namespace Screenbook
{
    // Store (MSIX) installs are updated by the Store and must not touch the Run key or shortcuts.
    static class Packaging
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetCurrentPackageFullName(ref int length, StringBuilder name);

        const int AppModelErrorNoPackage = 15700;
        static bool? packaged;

        public static bool IsPackaged
        {
            get
            {
                if (!packaged.HasValue)
                {
                    try
                    {
                        int length = 0;
                        packaged = GetCurrentPackageFullName(ref length, null) != AppModelErrorNoPackage;
                    }
                    catch (EntryPointNotFoundException) { packaged = false; } // Windows 7
                }
                return packaged.Value;
            }
        }

        // A StartupTask cannot pass --tray. Treat a packaged start within two minutes of the user's logon
        // (the start of this session's Explorer) as a start by Windows.
        public static bool LooksLikeLogonStart()
        {
            if (!IsPackaged) return false;
            try
            {
                int session = Process.GetCurrentProcess().SessionId;
                DateTime? logon = null;
                foreach (var p in Process.GetProcessesByName("explorer"))
                {
                    try
                    {
                        if (p.SessionId == session && (logon == null || p.StartTime < logon)) logon = p.StartTime;
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
                return logon.HasValue && DateTime.Now - logon.Value < TimeSpan.FromMinutes(2);
            }
            catch { return false; }
        }
    }

    // A newer GitHub release. ExeUrl and ShaUrl are only set when the release carries both files.
    sealed class UpdateInfo
    {
        public string Version;
        public string Url;
        public string ExeUrl;
        public string ShaUrl;
    }

    sealed class UpdateResult
    {
        public UpdateInfo Newer;   // null: up to date or check failed
        public string Error;       // null: the check itself worked
    }

    // Looks for a newer GitHub release and can install it: download, compare the SHA-256 published
    // with the release, swap the exe and restart. Store installs never get here.
    static class UpdateCheck
    {
        public const string Repository = "AngeloMontesano/screenbook";
        public const string ReleasesPage = "https://github.com/" + Repository + "/releases/latest";
        const string LatestApi = "https://api.github.com/repos/" + Repository + "/releases/latest";
        const string DownloadPrefix = "https://github.com/" + Repository + "/releases/download/";
        const string ExeName = Rename.ExeName;

        static HttpWebRequest Request(string url, Version current)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "Screenbook/" + current;
            request.Timeout = 15000;
            request.ReadWriteTimeout = 30000;
            return request;
        }

        public static UpdateResult Check(Version current)
        {
            try
            {
                var request = Request(LatestApi, current);
                request.Accept = "application/vnd.github+json";
                string body;
                try
                {
                    using (var response = (HttpWebResponse)request.GetResponse())
                    using (var reader = new System.IO.StreamReader(response.GetResponseStream(), Encoding.UTF8))
                        body = reader.ReadToEnd();
                }
                catch (WebException ex)
                {
                    var http = ex.Response as HttpWebResponse;
                    if (http != null && http.StatusCode == HttpStatusCode.NotFound)
                        return new UpdateResult { Error = L.T("Es wurde noch keine Version veröffentlicht.") };
                    throw;
                }

                var release = Json.Parse(body) as IDictionary<string, object>;
                if (release == null) return new UpdateResult();
                if (Json.Get(release, "draft") is bool && (bool)Json.Get(release, "draft")) return new UpdateResult();
                if (Json.Get(release, "prerelease") is bool && (bool)Json.Get(release, "prerelease")) return new UpdateResult();

                string tag = Json.Str(release, "tag_name").TrimStart('v', 'V');
                Version latest;
                if (!System.Version.TryParse(tag, out latest)) return new UpdateResult();
                if (Normalize(latest) <= Normalize(current)) return new UpdateResult();

                string url = Json.Str(release, "html_url");
                if (!url.StartsWith("https://github.com/" + Repository + "/", StringComparison.OrdinalIgnoreCase)) url = ReleasesPage;
                var info = new UpdateInfo { Version = tag, Url = url };

                var assets = Json.Get(release, "assets") as System.Collections.IEnumerable;
                if (assets != null)
                {
                    foreach (object raw in assets)
                    {
                        var asset = raw as IDictionary<string, object>;
                        if (asset == null) continue;
                        string name = Json.Str(asset, "name"), link = Json.Str(asset, "browser_download_url");
                        if (!link.StartsWith(DownloadPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                        if (name == ExeName) info.ExeUrl = link;
                        else if (name == ExeName + ".sha256") info.ShaUrl = link;
                    }
                }
                return new UpdateResult { Newer = info };
            }
            catch (Exception ex)
            {
                Errors.Log(ex, "Update check");
                return new UpdateResult { Error = Errors.Message(ex) };
            }
        }

        static Version Normalize(Version v)
        {
            return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
        }

        static byte[] Download(string url, Version current, int maxBytes)
        {
            var request = Request(url, current);
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var stream = response.GetResponseStream())
            using (var ms = new System.IO.MemoryStream())
            {
                var buffer = new byte[81920];
                int n;
                while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    ms.Write(buffer, 0, n);
                    if (ms.Length > maxBytes) throw new System.IO.InvalidDataException("Download too large");
                }
                return ms.ToArray();
            }
        }

        // Downloads the release exe next to the running one and puts it in its place. The running exe
        // cannot be overwritten but it can be renamed; the caller restarts into the new file.
        public static void Install(UpdateInfo update, Version current, string exePath)
        {
            if (Packaging.IsPackaged) throw new InvalidOperationException(L.T("Die Store-Version wird über den Microsoft Store aktualisiert."));
            if (update == null) throw new InvalidOperationException(L.T("Es wurde noch kein Update gefunden."));
            if (string.IsNullOrEmpty(update.ExeUrl) || string.IsNullOrEmpty(update.ShaUrl))
                throw new InvalidOperationException(L.T("Zu dieser Version gibt es keine Installationsdatei."));

            string folder = System.IO.Path.GetDirectoryName(exePath);
            string staged = System.IO.Path.Combine(folder, "Screenbook.update.exe");
            string old = System.IO.Path.Combine(folder, "Screenbook.old-" + DateTime.Now.ToString("HHmmss") + ".exe");

            byte[] exe = Download(update.ExeUrl, current, 64 * 1024 * 1024);
            string published = Encoding.ASCII.GetString(Download(update.ShaUrl, current, 4096)).Trim().Split(' ', '\t', '\r', '\n')[0];
            string actual;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                actual = BitConverter.ToString(sha.ComputeHash(exe)).Replace("-", "");
            if (published.Length != 64 || !string.Equals(published, actual, StringComparison.OrdinalIgnoreCase))
                throw new System.IO.InvalidDataException(L.T("Die Prüfsumme der heruntergeladenen Datei stimmt nicht. Das Update wurde nicht installiert."));

            try { System.IO.File.WriteAllBytes(staged, exe); }
            catch (UnauthorizedAccessException)
            {
                throw new InvalidOperationException(L.T("Der Programmordner ist schreibgeschützt. Bitte die neue Version von der Download-Seite laden."));
            }

            try
            {
                Version expected, found;
                var info = FileVersionInfo.GetVersionInfo(staged);
                if (!System.Version.TryParse(update.Version, out expected) ||
                    !System.Version.TryParse(info.FileMajorPart + "." + info.FileMinorPart + "." + info.FileBuildPart, out found) ||
                    Normalize(found) != Normalize(expected))
                    throw new System.IO.InvalidDataException(L.T("Die heruntergeladene Datei ist nicht die erwartete Version."));

                System.IO.File.Move(exePath, old);
                try { System.IO.File.Move(staged, exePath); }
                catch
                {
                    System.IO.File.Move(old, exePath); // put the working exe back
                    throw;
                }
            }
            finally
            {
                try { if (System.IO.File.Exists(staged)) System.IO.File.Delete(staged); } catch { }
            }
        }

        // Left behind by an earlier update (or a local build); the file is free once that process has ended.
        public static void RemoveOldFiles(string exePath)
        {
            try
            {
                string folder = System.IO.Path.GetDirectoryName(exePath);
                // Also the leftovers of versions up to 1.2, which were called ScreenshotDashboard.
                foreach (string pattern in new[] { "Screenbook.old-*.exe", Rename.OldName + ".old-*.exe" })
                    foreach (string file in System.IO.Directory.GetFiles(folder, pattern))
                        try { System.IO.File.Delete(file); } catch { }
            }
            catch { }
        }

        public static void OpenPage(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { Errors.Log(ex, "Opening release page"); }
        }
    }
}