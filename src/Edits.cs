using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;

namespace ScreenshotDashboard
{
    // Editing overwrites the screenshot file. The untouched original is kept aside on first save so it can be
    // restored, and the annotation objects are stored next to it so they stay editable.
    public sealed class EditStore
    {
        readonly App app;
        readonly object sync = new object();
        readonly Dictionary<string, long> revisions = new Dictionary<string, long>();

        public static string OriginalsDir { get { return Path.Combine(Paths.Local, "originals"); } }
        public static string DocsDir { get { return Path.Combine(Paths.Roaming, "edits"); } }

        public EditStore(App app)
        {
            this.app = app;
            foreach (string dir in new[] { DocsDir, OriginalsDir })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var fi in new DirectoryInfo(dir).GetFiles())
                    revisions[Path.GetFileNameWithoutExtension(fi.Name)] = fi.LastWriteTimeUtc.Ticks;
            }
        }

        static string Checked(string id)
        {
            if (string.IsNullOrEmpty(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains(".."))
                throw new ArgumentException(L.T("Ungültige Screenshot-ID"));
            return id;
        }

        static string DocPath(string id) { return Path.Combine(DocsDir, Checked(id) + ".json"); }

        static string FindOriginal(string id)
        {
            if (!Directory.Exists(OriginalsDir)) return null;
            var found = Directory.GetFiles(OriginalsDir, Checked(id) + ".*");
            return found.Length > 0 ? found[0] : null;
        }

        public bool IsEdited(string id) { lock (sync) return revisions.ContainsKey(id); }

        public long Revision(string id)
        {
            lock (sync)
            {
                long rev;
                return revisions.TryGetValue(id, out rev) ? rev : 0;
            }
        }

        public string OriginalOrCurrent(Shot shot) { return FindOriginal(shot.Id) ?? shot.FilePath; }

        public string LoadDoc(string id)
        {
            string path = DocPath(id);
            return File.Exists(path) ? Json.ReadShared(path) : null;
        }

        public void SaveDoc(string id, string json)
        {
            if (!(Json.Parse(json) is Dictionary<string, object>)) throw new ArgumentException(L.T("Ungültige Bearbeitungsdaten"));
            Json.WriteAtomic(DocPath(id), json);
            Touch(id);
        }

        readonly object imageLock = new object();

        // Serialised: two quick saves must not both take the first-save backup or share the temp file.
        public void SaveImage(Shot shot, byte[] png)
        {
            lock (imageLock) SaveImageLocked(shot, png);
        }

        void SaveImageLocked(Shot shot, byte[] png)
        {
            if (png == null || png.Length < 8) throw new ArgumentException(L.T("Leeres Bild"));
            string path = shot.FilePath;
            string ext = Path.GetExtension(path).ToLowerInvariant();

            Directory.CreateDirectory(OriginalsDir);
            if (FindOriginal(shot.Id) == null) File.Copy(path, Path.Combine(OriginalsDir, shot.Id + ext));

            var created = File.GetCreationTime(path);
            var written = File.GetLastWriteTime(path);
            string tmp = path + ".sd-tmp";
            try
            {
                if (ext == ".png")
                {
                    File.WriteAllBytes(tmp, png);
                }
                else
                {
                    using (var ms = new MemoryStream(png))
                    using (var img = Image.FromStream(ms))
                    {
                        if (ext == ".jpg" || ext == ".jpeg")
                        {
                            using (var flat = new Bitmap(img.Width, img.Height, PixelFormat.Format24bppRgb))
                            {
                                using (var g = Graphics.FromImage(flat))
                                {
                                    g.Clear(Color.White);
                                    g.DrawImage(img, 0, 0, img.Width, img.Height);
                                }
                                Imaging.SaveJpeg(flat, tmp, 92);
                            }
                        }
                        else img.Save(tmp, FormatFor(ext));
                    }
                }
                File.Copy(tmp, path, true);
            }
            finally
            {
                try { File.Delete(tmp); } catch { }
            }

            // Keep the capture date stable in the library.
            File.SetCreationTime(path, created);
            File.SetLastWriteTime(path, written);
            Touch(shot.Id);
            AfterChange(shot);
        }

        public void Restore(Shot shot)
        {
            string original = FindOriginal(shot.Id);
            if (original == null) throw new InvalidOperationException(L.T("Für dieses Bild gibt es kein gesichertes Original"));
            var created = File.GetCreationTime(shot.FilePath);
            var written = File.GetLastWriteTime(shot.FilePath);
            File.Copy(original, shot.FilePath, true);
            File.SetCreationTime(shot.FilePath, created);
            File.SetLastWriteTime(shot.FilePath, written);
            File.Delete(original);
            string doc = DocPath(shot.Id);
            if (File.Exists(doc)) File.Delete(doc);
            lock (sync) revisions.Remove(shot.Id);
            AfterChange(shot);
        }

        public void Forget(string id)
        {
            string original = FindOriginal(id);
            if (original != null) File.Delete(original);
            string doc = DocPath(id);
            if (File.Exists(doc)) File.Delete(doc);
            lock (sync) revisions.Remove(id);
        }

        public void Rename(string oldId, string newId)
        {
            string original = FindOriginal(oldId);
            if (original != null) File.Move(original, Path.Combine(OriginalsDir, Checked(newId) + Path.GetExtension(original)));
            string doc = DocPath(oldId);
            if (File.Exists(doc)) File.Move(doc, DocPath(newId));
            lock (sync)
            {
                long rev;
                if (revisions.TryGetValue(oldId, out rev))
                {
                    revisions.Remove(oldId);
                    revisions[newId] = rev;
                }
            }
        }

        void Touch(string id)
        {
            lock (sync) revisions[id] = DateTime.UtcNow.Ticks;
        }

        // The pixels changed: drop the cached thumbnail and recognize the text again, so blurred
        // content also disappears from the search.
        void AfterChange(Shot shot)
        {
            try { File.Delete(Path.Combine(Paths.Thumbs, shot.Id + ".jpg")); } catch { }
            app.OcrIndex.Remove(shot.Id);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (app.Ocr.IsAvailable) app.OcrIndex.Set(shot.Id, app.Ocr.Recognize(shot.FilePath), app.Ocr.Language);
                }
                catch (Exception ex) { Errors.Log(ex, "OCR after edit"); }
            });
            app.Library.RequestScan(0);
        }

        static ImageFormat FormatFor(string ext)
        {
            switch (ext)
            {
                case ".bmp": return ImageFormat.Bmp;
                case ".gif": return ImageFormat.Gif;
                case ".tif":
                case ".tiff": return ImageFormat.Tiff;
                default: return ImageFormat.Png;
            }
        }
    }
}
