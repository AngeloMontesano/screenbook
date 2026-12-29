using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace Screenbook
{
    static class Paths
    {
        // The environment variable SCREENBOOK_DATA names a folder for a separate set of data. An instance started
        // with it runs next to the normal one and leaves its settings, autostart and shortcuts alone. The
        // pictures in the documentation are taken that way (tools\doc-shots).
        public static readonly string Profile = (Environment.GetEnvironmentVariable("SCREENBOOK_DATA") ?? "").Trim();
        public static bool Separate { get { return Profile.Length > 0; } }

        public static readonly string Roaming = Separate
            ? Path.Combine(Profile, "Roaming")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Screenbook");
        public static readonly string Local = Separate
            ? Path.Combine(Profile, "Local")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Screenbook");

        public static string Settings { get { return Path.Combine(Roaming, "settings.json"); } }
        public static string OcrIndex { get { return Path.Combine(Roaming, "ocr-index.json"); } }
        public static string Thumbs { get { return Path.Combine(Local, "thumbs"); } }
        public static string FolderCache { get { return Path.Combine(Local, "folder-cache.json"); } }
        public static string EdgeProfile { get { return Path.Combine(Local, "WindowProfile"); } }
        // Up to version 1.4. Edge signed that one in with the Windows account and synchronised it.
        public static string OldEdgeProfile { get { return Path.Combine(Local, "EdgeProfile"); } }
        public static string Instance { get { return Path.Combine(Local, "instance.json"); } }
        public static string ErrorLog { get { return Path.Combine(Local, "error.log"); } }
        // A Store package keeps AppData private and deletes it on uninstall, so its backups go to Documents.
        public static string DefaultBackupFolder
        {
            get
            {
                return Packaging.IsPackaged
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Screenbook", "Backups")
                    : Path.Combine(Roaming, "backups");
            }
        }


        public static string DefaultScreenshotFolder
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
            }
        }
    }

    static class Json
    {
        static JavaScriptSerializer Create()
        {
            var s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            s.RecursionLimit = 100;
            return s;
        }

        public static string Serialize(object value) { return Create().Serialize(value); }
        public static object Parse(string text) { return Create().DeserializeObject(text); }
        public static T Deserialize<T>(string text) { return Create().Deserialize<T>(text); }

        public static object Get(IDictionary<string, object> d, string key)
        {
            if (d == null) return null;
            object v;
            if (d.TryGetValue(key, out v)) return v;
            foreach (var kv in d)
                if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            return null;
        }

        public static string Str(IDictionary<string, object> d, string key)
        {
            object v = Get(d, key);
            return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        public static long Num(IDictionary<string, object> d, string key)
        {
            object v = Get(d, key);
            if (v == null) return 0;
            try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); } catch { return 0; }
        }

        // Other programs may write the file while we read it.
        public static string ReadShared(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(fs, Encoding.UTF8, true))
                return reader.ReadToEnd();
        }

        static readonly Dictionary<string, object> fileLocks = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        static object LockFor(string path)
        {
            lock (fileLocks)
            {
                object l;
                if (!fileLocks.TryGetValue(path, out l)) fileLocks[path] = l = new object();
                return l;
            }
        }

        // One writer per file at a time, each with its own temp file, so parallel requests never collide.
        public static void WriteAtomic(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            lock (LockFor(path))
            {
                string tmp = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                try
                {
                    if (File.Exists(path)) File.Replace(tmp, path, null);
                    else File.Move(tmp, path);
                }
                catch (IOException)
                {
                    File.Copy(tmp, path, true);
                }
                finally
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
        }
    }

    static class Errors
    {
        public static Exception Unwrap(Exception ex)
        {
            while (true)
            {
                var tie = ex as TargetInvocationException;
                if (tie != null && tie.InnerException != null) { ex = tie.InnerException; continue; }
                var agg = ex as AggregateException;
                if (agg != null && agg.InnerException != null) { ex = agg.InnerException; continue; }
                return ex;
            }
        }

        public static string Message(Exception ex) { return Unwrap(ex).Message; }

        public static void Log(Exception ex, string context = null)
        {
            try
            {
                Directory.CreateDirectory(Paths.Local);
                var info = new FileInfo(Paths.ErrorLog);
                if (info.Exists && info.Length > 1024 * 1024) info.Delete();
                File.AppendAllText(Paths.ErrorLog, string.Format("[{0:s}] {1}{2}{3}\r\n",
                    DateTime.Now, context == null ? "" : context + ": ", Environment.NewLine,
                    ex == null ? "(null)" : Unwrap(ex).ToString()));
            }
            catch { }
        }
    }
}
