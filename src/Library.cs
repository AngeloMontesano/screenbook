using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ScreenshotDashboard
{
    public class FolderSource
    {
        public string Id { get; set; }
        public string Path { get; set; }
        public bool Recursive { get; set; }
        public bool Enabled { get; set; }

        public FolderSource()
        {
            Recursive = true;
            Enabled = true;
        }
    }

    public class AppSettings
    {
        public bool GreenshotEnabled { get; set; }
        public string GreenshotDataDir { get; set; }
        public List<FolderSource> Folders { get; set; }
        public bool AutoOcr { get; set; }
        public string OcrLanguage { get; set; }
        public bool OpenWindowOnStart { get; set; }
        public bool BackupEnabled { get; set; }
        public string BackupFolder { get; set; }
        public int BackupKeep { get; set; }
        public string CaptureFolder { get; set; }
        public string CaptureFormat { get; set; }
        public bool CaptureToClipboard { get; set; }
        public bool CapturePreview { get; set; }
        public int CaptureDelay { get; set; }
        public Dictionary<string, string> Hotkeys { get; set; }
        public bool CleanupEnabled { get; set; }
        public int CleanupDays { get; set; }
        public string CleanupFolder { get; set; }

        public static Dictionary<string, string> DefaultHotkeys()
        {
            return new Dictionary<string, string>
            {
                { "region", "PrintScreen" },
                { "window", "Alt+PrintScreen" },
                { "fullscreen", "Ctrl+PrintScreen" },
                { "scrolling", "Ctrl+Shift+PrintScreen" },
                { "delayed", "Shift+PrintScreen" },
                { "text", "Ctrl+Alt+PrintScreen" },
                { "clicks", "" },
                { "gif", "" }
            };
        }

        public AppSettings()
        {
            GreenshotEnabled = true;
            GreenshotDataDir = Paths.DefaultGreenshotDir;
            Folders = new List<FolderSource>();
            BackupEnabled = true;
            BackupFolder = Paths.DefaultBackupFolder;
            BackupKeep = 10;
            CaptureFolder = Paths.DefaultScreenshotFolder;
            CaptureFormat = "png";
            CaptureToClipboard = true;
            CapturePreview = true;
            CaptureDelay = 5;
            Hotkeys = DefaultHotkeys();
            CleanupDays = 90;
            CleanupFolder = DefaultArchiveFolder;
        }

        public static string DefaultArchiveFolder
        {
            get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots-Archiv"); }
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(Paths.Settings))
                {
                    var loaded = Json.Deserialize<AppSettings>(Json.ReadShared(Paths.Settings));
                    if (loaded != null)
                    {
                        loaded.Normalize();
                        return loaded;
                    }
                }
            }
            catch (Exception ex) { Errors.Log(ex, "Loading settings"); }

            var defaults = new AppSettings();
            if (Directory.Exists(Paths.DefaultScreenshotFolder))
                defaults.Folders.Add(new FolderSource { Path = Paths.DefaultScreenshotFolder });
            defaults.Normalize();
            return defaults;
        }

        public void Save() { Json.WriteAtomic(Paths.Settings, Json.Serialize(this)); }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(GreenshotDataDir)) GreenshotDataDir = Paths.DefaultGreenshotDir;
            if (string.IsNullOrWhiteSpace(BackupFolder)) BackupFolder = Paths.DefaultBackupFolder;
            if (BackupKeep < 1 || BackupKeep > 365) BackupKeep = 10;
            if (string.IsNullOrWhiteSpace(CaptureFolder)) CaptureFolder = Paths.DefaultScreenshotFolder;
            CaptureFolder = CaptureFolder.Trim();
            if (CaptureFormat != "jpg") CaptureFormat = "png";
            if (CaptureDelay < 1 || CaptureDelay > 60) CaptureDelay = 5;
            if (CleanupDays < 7 || CleanupDays > 3650) CleanupDays = 90;
            if (string.IsNullOrWhiteSpace(CleanupFolder)) CleanupFolder = DefaultArchiveFolder;
            CleanupFolder = CleanupFolder.Trim();
            if (string.IsNullOrWhiteSpace(OcrLanguage)) OcrLanguage = "auto";
            if (Hotkeys == null) Hotkeys = DefaultHotkeys();
            foreach (var kv in DefaultHotkeys())
                if (!Hotkeys.ContainsKey(kv.Key)) Hotkeys[kv.Key] = kv.Value;
            if (Folders == null) Folders = new List<FolderSource>();
            Folders = Folders.Where(f => f != null && !string.IsNullOrWhiteSpace(f.Path)).ToList();
            foreach (var f in Folders)
            {
                f.Path = f.Path.Trim();
                if (string.IsNullOrEmpty(f.Id)) f.Id = "d" + Guid.NewGuid().ToString("N").Substring(0, 12);
            }
        }
    }

    public class Shot
    {
        public string Id, Source, SourceName, FilePath, ThumbPath, Title, CaptureMode;
        public DateTime CaptureTime;
        public int Width, Height;
        public long FileSizeBytes;
        public Dictionary<string, string> MetaData;
    }

    public sealed class Library
    {
        static readonly HashSet<string> ImageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp" };

        readonly object sync = new object();
        readonly object scanGate = new object();
        readonly object thumbGate = new object();
        readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        readonly Timer scanTimer;
        readonly Dictionary<string, object[]> dimCache = new Dictionary<string, object[]>();

        List<Shot> shots = new List<Shot>();
        Dictionary<string, Shot> byId = new Dictionary<string, Shot>();
        List<Dictionary<string, object>> sources = new List<Dictionary<string, object>>();
        AppSettings settings;
        bool dimCacheDirty;
        int version;
        volatile bool scanning;
        volatile bool rescanPending;

        public event Action Changed;
        public CaptureLog CaptureLog { get; set; }

        public Library()
        {
            scanTimer = new Timer(delegate { RunScan(); }, null, Timeout.Infinite, Timeout.Infinite);
            LoadDimCache();
        }

        public int Version { get { return version; } }
        public bool Scanning { get { return scanning; } }

        public void Configure(AppSettings s)
        {
            lock (sync) settings = s;
            RebuildWatchers();
            RequestScan(0);
        }

        public void RequestScan(int delayMs) { scanTimer.Change(delayMs, Timeout.Infinite); }

        public List<Shot> Snapshot() { lock (sync) return shots; }
        public List<Dictionary<string, object>> Sources() { lock (sync) return sources; }

        public Shot Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (sync)
            {
                Shot s;
                return byId.TryGetValue(id, out s) ? s : null;
            }
        }

        // --- Scanning -----------------------------------------------------

        void RunScan()
        {
            if (!Monitor.TryEnter(scanGate)) { rescanPending = true; return; }
            try
            {
                do
                {
                    rescanPending = false;
                    scanning = true;
                    Scan();
                } while (rescanPending);
            }
            catch (Exception ex) { Errors.Log(ex, "Scan"); }
            finally
            {
                scanning = false;
                Monitor.Exit(scanGate);
            }
        }

        void Scan()
        {
            AppSettings s;
            lock (sync) s = settings;
            if (s == null) return;

            var list = new List<Shot>();
            var info = new List<Dictionary<string, object>>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (s.GreenshotEnabled)
            {
                bool exists = File.Exists(Path.Combine(s.GreenshotDataDir, "screenshots.json"));
                var greenshot = exists ? LoadGreenshot(s.GreenshotDataDir) : new List<Shot>();
                foreach (var shot in greenshot)
                {
                    list.Add(shot);
                    if (!string.IsNullOrEmpty(shot.FilePath)) seen.Add(FullPath(shot.FilePath));
                }
                info.Add(SourceInfo("greenshot", "Greenshot", "greenshot", s.GreenshotDataDir, greenshot.Count, exists));
            }

            foreach (var folder in s.Folders)
            {
                if (!folder.Enabled) continue;
                string name = FolderName(folder.Path);
                bool exists = Directory.Exists(folder.Path);
                int count = 0;
                if (exists)
                {
                    foreach (string file in EnumerateImages(folder.Path, folder.Recursive))
                    {
                        string full = FullPath(file);
                        if (full.StartsWith(Paths.Local, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!seen.Add(full)) continue;
                        var shot = FromFile(full, folder.Id, name);
                        if (shot == null) continue;
                        list.Add(shot);
                        count++;
                    }
                }
                info.Add(SourceInfo(folder.Id, name, "folder", folder.Path, count, exists));
            }

            var map = new Dictionary<string, Shot>();
            foreach (var shot in list) map[shot.Id] = shot;

            lock (sync)
            {
                shots = list;
                byId = map;
                sources = info;
                version++;
            }

            SaveDimCache();
            var handler = Changed;
            if (handler != null) handler();
        }

        static Dictionary<string, object> SourceInfo(string id, string name, string type, string path, int count, bool exists)
        {
            return new Dictionary<string, object>
            {
                { "id", id }, { "name", name }, { "type", type }, { "path", path }, { "count", count }, { "exists", exists }
            };
        }

        static string FolderName(string path)
        {
            string trimmed = path.TrimEnd('\\', '/');
            string name = Path.GetFileName(trimmed);
            return string.IsNullOrEmpty(name) ? path : name;
        }

        static string FullPath(string path)
        {
            try { return Path.GetFullPath(path); } catch { return path; }
        }

        static IEnumerable<string> EnumerateImages(string root, bool recursive)
        {
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string dir = pending.Pop();
                string[] files = null, dirs = null;
                try { files = Directory.GetFiles(dir); } catch { }
                if (files != null)
                    foreach (string f in files)
                        if (ImageExtensions.Contains(Path.GetExtension(f))) yield return f;

                if (!recursive) continue;
                try { dirs = Directory.GetDirectories(dir); } catch { }
                if (dirs == null) continue;
                foreach (string d in dirs)
                {
                    FileAttributes attr;
                    try { attr = File.GetAttributes(d); } catch { continue; }
                    if ((attr & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue;
                    pending.Push(d);
                }
            }
        }

        Shot FromFile(string file, string sourceId, string sourceName)
        {
            FileInfo fi;
            try
            {
                fi = new FileInfo(file);
                if (!fi.Exists) return null;
            }
            catch { return null; }

            int w, h;
            ReadDimensions(fi, out w, out h);

            string name = Path.GetFileNameWithoutExtension(fi.Name);
            DateTime captured;
            string windowTitle;
            bool parsed = ParseFileName(name, out captured, out windowTitle);

            var meta = new Dictionary<string, string>();
            string mode = "";
            var logged = CaptureLog == null ? null : CaptureLog.Get(fi.FullName);
            if (logged != null)
            {
                mode = Json.Str(logged, "mode");
                foreach (string key in new[] { "window title", "app", "process" })
                {
                    string v = Json.Str(logged, key);
                    if (v.Length > 0) meta[key] = v;
                }
                if (meta.ContainsKey("window title")) windowTitle = meta["window title"];
            }
            if (!string.IsNullOrEmpty(windowTitle)) meta["window title"] = windowTitle;
            meta["file name"] = fi.Name;
            meta["folder"] = fi.DirectoryName;

            return new Shot
            {
                Id = IdForPath(fi.FullName),
                Source = sourceId,
                SourceName = sourceName,
                FilePath = fi.FullName,
                Title = string.IsNullOrEmpty(windowTitle) ? name : windowTitle,
                CaptureMode = mode,
                CaptureTime = parsed ? captured : fi.LastWriteTime,
                Width = w,
                Height = h,
                FileSizeBytes = fi.Length,
                MetaData = meta
            };
        }

        // Greenshot default "2026-11-23 08_40_21-Window title", Snipping Tool "Screenshot 2026-11-23 084021",
        // Snagit-style "2026-01-26_16-28-34".
        static readonly Regex TimestampName = new Regex(
            @"^(?:Screenshot[ _])?(\d{4})-(\d{2})-(\d{2})[ _T]?(\d{2})[-_.]?(\d{2})[-_.]?(\d{2})(?:[ _-]+(.*))?$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        static bool ParseFileName(string name, out DateTime captured, out string windowTitle)
        {
            captured = DateTime.MinValue;
            windowTitle = null;
            var m = TimestampName.Match(name);
            if (!m.Success) return false;
            try
            {
                captured = new DateTime(
                    int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value),
                    int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value), int.Parse(m.Groups[6].Value),
                    DateTimeKind.Local);
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
            string title = m.Groups[7].Value.Trim();
            if (title.Length > 0) windowTitle = title;
            return true;
        }

        public static string IdForPath(string path)
        {
            return "f" + Hash(FullPath(path).ToLowerInvariant());
        }

        static string Hash(string text)
        {
            using (var sha = SHA1.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder();
                for (int i = 0; i < 12; i++) sb.Append(bytes[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static List<Shot> LoadGreenshot(string dir)
        {
            var result = new List<Shot>();
            object parsed;
            try { parsed = Json.Parse(Json.ReadShared(Path.Combine(dir, "screenshots.json"))); }
            catch (Exception ex)
            {
                Errors.Log(ex, "Reading Greenshot database");
                return result;
            }

            var items = parsed as object[];
            if (items == null)
            {
                var list = parsed as ArrayList;
                if (list == null) return result;
                items = list.ToArray();
            }

            string thumbDir = Path.Combine(dir, "thumbnails");
            string captureDir = Path.Combine(dir, "captures");

            foreach (object o in items)
            {
                var d = o as Dictionary<string, object>;
                if (d == null) continue;
                string id = Json.Str(d, "Id");
                if (string.IsNullOrEmpty(id)) continue;

                string file = Json.Str(d, "FilePath");
                if (string.IsNullOrEmpty(file) || !File.Exists(file))
                {
                    string capture = Path.Combine(captureDir, id + ".png");
                    if (File.Exists(capture)) file = capture;
                }
                // Deleted screenshots stay in Greenshot's database; hide them.
                if (string.IsNullOrEmpty(file) || !File.Exists(file)) continue;

                string thumbName = Json.Str(d, "ThumbnailFileName");
                if (string.IsNullOrEmpty(thumbName)) thumbName = id + ".png";

                var meta = new Dictionary<string, string>();
                var md = Json.Get(d, "MetaData") as Dictionary<string, object>;
                if (md != null)
                    foreach (var kv in md)
                        meta[kv.Key] = kv.Value == null ? "" : Convert.ToString(kv.Value, CultureInfo.InvariantCulture);

                result.Add(new Shot
                {
                    Id = id,
                    Source = "greenshot",
                    SourceName = "Greenshot",
                    FilePath = file,
                    ThumbPath = Path.Combine(thumbDir, Path.GetFileName(thumbName)),
                    Title = Json.Str(d, "Title"),
                    CaptureMode = Json.Str(d, "CaptureMode"),
                    CaptureTime = ParseTime(Json.Get(d, "CaptureTime")),
                    Width = (int)Json.Num(d, "Width"),
                    Height = (int)Json.Num(d, "Height"),
                    FileSizeBytes = Json.Num(d, "FileSizeBytes"),
                    MetaData = meta
                });
            }
            return result;
        }

        static DateTime ParseTime(object value)
        {
            if (value is DateTime)
            {
                var t = (DateTime)value;
                return t.Kind == DateTimeKind.Utc ? t.ToLocalTime() : t;
            }
            var s = value as string;
            DateTimeOffset dto;
            if (s != null && DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out dto))
                return dto.LocalDateTime;
            return DateTime.MinValue;
        }

        // --- Dimension cache ------------------------------------------------

        void ReadDimensions(FileInfo fi, out int w, out int h)
        {
            w = 0;
            h = 0;
            string key = fi.FullName.ToLowerInvariant();
            long ticks = fi.LastWriteTimeUtc.Ticks;
            object[] cached;
            lock (dimCache)
            {
                if (dimCache.TryGetValue(key, out cached) && cached.Length == 4 &&
                    Convert.ToInt64(cached[0]) == fi.Length && Convert.ToInt64(cached[1]) == ticks)
                {
                    w = Convert.ToInt32(cached[2]);
                    h = Convert.ToInt32(cached[3]);
                    return;
                }
            }

            try
            {
                using (var fs = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var img = Image.FromStream(fs, false, false))
                {
                    w = img.Width;
                    h = img.Height;
                }
            }
            catch { }

            lock (dimCache)
            {
                dimCache[key] = new object[] { fi.Length, ticks, w, h };
                dimCacheDirty = true;
            }
        }

        void LoadDimCache()
        {
            try
            {
                if (!File.Exists(Paths.FolderCache)) return;
                var d = Json.Parse(Json.ReadShared(Paths.FolderCache)) as Dictionary<string, object>;
                if (d == null) return;
                foreach (var kv in d)
                {
                    var arr = kv.Value as object[];
                    if (arr == null)
                    {
                        var al = kv.Value as ArrayList;
                        if (al != null) arr = al.ToArray();
                    }
                    if (arr != null && arr.Length == 4) dimCache[kv.Key] = arr;
                }
            }
            catch (Exception ex) { Errors.Log(ex, "Loading folder cache"); }
        }

        void SaveDimCache()
        {
            string json;
            lock (dimCache)
            {
                if (!dimCacheDirty) return;
                json = Json.Serialize(dimCache);
                dimCacheDirty = false;
            }
            try { Json.WriteAtomic(Paths.FolderCache, json); } catch (Exception ex) { Errors.Log(ex, "Saving folder cache"); }
        }

        // --- Watching -------------------------------------------------------

        void RebuildWatchers()
        {
            AppSettings s;
            lock (sync) s = settings;
            lock (watchers)
            {
                foreach (var w in watchers) w.Dispose();
                watchers.Clear();
                if (s == null) return;
                if (s.GreenshotEnabled && Directory.Exists(s.GreenshotDataDir))
                    AddWatcher(s.GreenshotDataDir, "screenshots.json", false);
                foreach (var f in s.Folders)
                    if (f.Enabled && Directory.Exists(f.Path)) AddWatcher(f.Path, "*", f.Recursive);
            }
        }

        void AddWatcher(string path, string filter, bool recursive)
        {
            try
            {
                var w = new FileSystemWatcher(path, filter)
                {
                    IncludeSubdirectories = recursive,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
                    InternalBufferSize = 64 * 1024
                };
                FileSystemEventHandler changed = delegate { RequestScan(1500); };
                w.Created += changed;
                w.Changed += changed;
                w.Deleted += changed;
                w.Renamed += delegate { RequestScan(1500); };
                w.Error += delegate { RequestScan(1500); };
                w.EnableRaisingEvents = true;
                watchers.Add(w);
            }
            catch (Exception ex) { Errors.Log(ex, "Watching " + path); }
        }

        // --- Thumbnails -----------------------------------------------------

        public Func<string, bool> IsEdited { get; set; }

        public string ThumbnailFile(Shot shot)
        {
            // Greenshot's own thumbnail shows the unedited image.
            bool edited = IsEdited != null && IsEdited(shot.Id);
            if (!edited && !string.IsNullOrEmpty(shot.ThumbPath) && File.Exists(shot.ThumbPath)) return shot.ThumbPath;
            if (string.IsNullOrEmpty(shot.FilePath) || !File.Exists(shot.FilePath)) return null;

            string cache = Path.Combine(Paths.Thumbs, shot.Id + ".jpg");
            DateTime sourceTime = File.GetLastWriteTimeUtc(shot.FilePath);
            if (File.Exists(cache) && File.GetLastWriteTimeUtc(cache) >= sourceTime) return cache;

            lock (thumbGate)
            {
                if (File.Exists(cache) && File.GetLastWriteTimeUtc(cache) >= sourceTime) return cache;
                Directory.CreateDirectory(Paths.Thumbs);
                using (var src = Imaging.Load(shot.FilePath))
                using (var thumb = Imaging.Fit(src, 360, 260))
                    Imaging.SaveJpeg(thumb, cache, 85);
            }
            return cache;
        }
    }

    static class Imaging
    {
        public static Bitmap Load(string path)
        {
            using (var ms = new MemoryStream(File.ReadAllBytes(path)))
            using (var img = Image.FromStream(ms))
                return new Bitmap(img);
        }

        public static Bitmap Fit(Image src, int maxW, int maxH)
        {
            double ratio = Math.Min(1.0, Math.Min(maxW / (double)src.Width, maxH / (double)src.Height));
            int w = Math.Max(1, (int)Math.Round(src.Width * ratio));
            int h = Math.Max(1, (int)Math.Round(src.Height * ratio));
            var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, w, h));
            }
            return bmp;
        }

        public static void SaveJpeg(Image img, string path, long quality)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write)) SaveJpeg(img, fs, quality);
        }

        public static void SaveJpeg(Image img, Stream stream, long quality)
        {
            var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using (var p = new EncoderParameters(1))
            {
                p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                img.Save(stream, codec, p);
            }
        }
    }
}
