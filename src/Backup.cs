using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;

namespace Screenbook
{
    // Zips settings, OCR index, capture log, notes and view settings. Screenshots and editor originals are not included.
    public sealed class BackupService
    {
        const string Prefix = "Screenbook-backup-";
        const string OldPrefix = Rename.OldName + "-backup-"; // up to version 1.2

        static IEnumerable<FileInfo> Archives(string folder, string suffix)
        {
            var dir = new DirectoryInfo(folder);
            return dir.GetFiles(Prefix + suffix).Concat(dir.GetFiles(OldPrefix + suffix));
        }
        const string SettingsEntry = "settings.json";
        const string OcrEntry = "ocr-index.json";
        const string CapturesEntry = "captures.json";
        const string NotesEntry = "notes.json";
        const string UiEntry = "ui.json";

        readonly App app;
        readonly object gate = new object();
        readonly Timer timer;

        public string LastError { get; private set; }

        public BackupService(App app)
        {
            this.app = app;
            timer = new Timer(delegate { TryAutoBackup(); }, null, TimeSpan.FromMinutes(2), TimeSpan.FromHours(1));
        }

        string Folder
        {
            get
            {
                lock (app.Settings) return app.Settings.BackupFolder;
            }
        }

        public List<Dictionary<string, object>> List()
        {
            var result = new List<Dictionary<string, object>>();
            string folder = Folder;
            if (!Directory.Exists(folder)) return result;
            foreach (var fi in Archives(folder, "*.zip").OrderByDescending(f => f.LastWriteTime))
            {
                result.Add(new Dictionary<string, object>
                {
                    { "name", fi.Name },
                    { "time", fi.LastWriteTime.ToString("yyyy-MM-dd'T'HH:mm:ss") },
                    { "size", fi.Length },
                    { "kind", KindOf(fi.Name) }
                });
            }
            return result;
        }

        static string KindOf(string name)
        {
            if (name.EndsWith("-auto.zip", StringComparison.OrdinalIgnoreCase)) return "auto";
            if (name.EndsWith("-before-restore.zip", StringComparison.OrdinalIgnoreCase)) return "before-restore";
            return "manual";
        }

        public Dictionary<string, object> Create(string kind)
        {
            lock (gate)
            {
                app.OcrIndex.Flush();
                string folder = Folder;
                Directory.CreateDirectory(folder);

                string name = Prefix + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + "-" + kind + ".zip";
                string target = Path.Combine(folder, name);
                string tmp = target + ".tmp";

                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    AddFile(zip, SettingsEntry, Paths.Settings);
                    AddFile(zip, OcrEntry, Paths.OcrIndex);
                    AddFile(zip, CapturesEntry, CaptureLog.FilePath);
                    AddFile(zip, NotesEntry, NoteStore.FilePath);
                    AddFile(zip, UiEntry, UiPrefs.FilePath);
                    AddText(zip, "backup-info.json", Json.Serialize(new Dictionary<string, object>
                    {
                        { "created", DateTime.Now.ToString("o") },
                        { "kind", kind },
                        { "computer", Environment.MachineName },
                        { "screenshots", app.Library.Snapshot().Count },
                        { "ocrEntries", app.OcrIndex.Count }
                    }));
                }
                File.Move(tmp, target);
                Prune(folder);
                LastError = null;

                var info = new FileInfo(target);
                return new Dictionary<string, object>
                {
                    { "name", info.Name }, { "time", info.LastWriteTime.ToString("yyyy-MM-dd'T'HH:mm:ss") },
                    { "size", info.Length }, { "kind", kind }
                };
            }
        }

        static void AddFile(ZipArchive zip, string entryName, string path)
        {
            if (!File.Exists(path)) return;
            AddText(zip, entryName, Json.ReadShared(path));
        }

        static void AddText(ZipArchive zip, string entryName, string text)
        {
            var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
            using (var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
                writer.Write(text);
        }

        void Prune(string folder)
        {
            int keep;
            lock (app.Settings) keep = Math.Max(1, app.Settings.BackupKeep);
            // Safety copies taken before a restore are kept separately from the regular rotation.
            var regular = Archives(folder, "*.zip")
                .Where(f => KindOf(f.Name) != "before-restore")
                .OrderByDescending(f => f.LastWriteTime)
                .Skip(keep);
            foreach (var old in regular)
            {
                try { old.Delete(); } catch (Exception ex) { Errors.Log(ex, "Deleting old backup"); }
            }
            var safety = Archives(folder, "*-before-restore.zip")
                .OrderByDescending(f => f.LastWriteTime)
                .Skip(3);
            foreach (var old in safety)
            {
                try { old.Delete(); } catch { }
            }
        }

        void TryAutoBackup()
        {
            try
            {
                string folder;
                lock (app.Settings)
                {
                    if (!app.Settings.BackupEnabled) return;
                    folder = app.Settings.BackupFolder;
                }

                DateTime newest = DateTime.MinValue;
                if (Directory.Exists(folder))
                {
                    var last = Archives(folder, "*.zip").OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
                    if (last != null) newest = last.LastWriteTime;
                }
                if (DateTime.Now - newest < TimeSpan.FromHours(24)) return;

                app.OcrIndex.Flush();
                DateTime changed = new[] { Paths.Settings, Paths.OcrIndex, NoteStore.FilePath, UiPrefs.FilePath }
                    .Where(p => File.Exists(p)).Select(p => File.GetLastWriteTime(p)).DefaultIfEmpty(DateTime.MinValue).Max();
                if (newest != DateTime.MinValue && changed <= newest) return;

                Create("auto");
            }
            catch (Exception ex)
            {
                LastError = Errors.Message(ex);
                Errors.Log(ex, "Automatic backup");
            }
        }

        public void Restore(string name)
        {
            if (string.IsNullOrEmpty(name) || name != Path.GetFileName(name) ||
                !(name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) || name.StartsWith(OldPrefix, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException(L.T("Ungültiger Backup-Name"));
            string path = Path.Combine(Folder, name);
            if (!File.Exists(path)) throw new FileNotFoundException(L.T("Backup nicht gefunden"), name);

            string settingsJson = null, ocrJson = null, capturesJson = null, notesJson = null, uiJson = null;
            using (var zip = ZipFile.OpenRead(path))
            {
                settingsJson = ReadEntry(zip, SettingsEntry);
                ocrJson = ReadEntry(zip, OcrEntry);
                capturesJson = ReadEntry(zip, CapturesEntry);
                notesJson = ReadEntry(zip, NotesEntry);
                uiJson = ReadEntry(zip, UiEntry);
            }
            if (settingsJson == null && ocrJson == null) throw new InvalidDataException(L.T("Das Backup enthält keine Daten"));

            Create("before-restore");

            if (ocrJson != null) app.OcrIndex.ReplaceWith(ocrJson);
            if (capturesJson != null)
            {
                app.CaptureLog.LoadJson(capturesJson);
                Json.WriteAtomic(CaptureLog.FilePath, capturesJson);
            }
            if (notesJson != null)
            {
                app.Notes.LoadJson(notesJson);
                Json.WriteAtomic(NoteStore.FilePath, notesJson);
            }
            if (uiJson != null)
            {
                app.UiPrefs.LoadJson(uiJson);
                Json.WriteAtomic(UiPrefs.FilePath, uiJson);
            }
            if (settingsJson != null)
            {
                var restored = Json.Deserialize<AppSettings>(settingsJson);
                if (restored != null) app.ApplySettings(restored, null);
            }
        }

        static string ReadEntry(ZipArchive zip, string name)
        {
            var entry = zip.GetEntry(name);
            if (entry == null) return null;
            using (var reader = new StreamReader(entry.Open(), Encoding.UTF8, true))
                return reader.ReadToEnd();
        }
    }
}
