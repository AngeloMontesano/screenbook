using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace ScreenshotDashboard
{
    // Moves old screenshots out of the watched folders into an archive (year\month), keeping favourites.
    // Only files from folder sources are moved; Greenshot keeps track of its own files.
    public sealed class CleanupService
    {
        readonly App app;
        readonly Timer timer;
        readonly object gate = new object();

        static string LastRunFile { get { return Path.Combine(Paths.Local, "cleanup-last.txt"); } }

        public CleanupService(App app)
        {
            this.app = app;
            timer = new Timer(delegate { TryAutoRun(); }, null, TimeSpan.FromMinutes(10), TimeSpan.FromHours(6));
        }

        public List<Shot> Candidates()
        {
            int days;
            string archive;
            lock (app.Settings)
            {
                days = app.Settings.CleanupDays;
                archive = app.Settings.CleanupFolder;
            }
            DateTime cutoff = DateTime.Now.AddDays(-days);
            string archiveRoot = Path.GetFullPath(archive).TrimEnd('\\') + "\\";
            return app.Library.Snapshot().Where(s =>
                s.Source != "greenshot" &&
                !string.IsNullOrEmpty(s.FilePath) &&
                s.CaptureTime != DateTime.MinValue && s.CaptureTime < cutoff &&
                !s.FilePath.StartsWith(archiveRoot, StringComparison.OrdinalIgnoreCase) &&
                !app.Notes.IsFavorite(s.Id) &&
                File.Exists(s.FilePath)).ToList();
        }

        public int Run()
        {
            lock (gate)
            {
                string archive;
                lock (app.Settings) archive = app.Settings.CleanupFolder;
                int moved = 0;
                foreach (var shot in Candidates())
                {
                    try
                    {
                        string dir = Path.Combine(archive, shot.CaptureTime.ToString("yyyy"), shot.CaptureTime.ToString("MM"));
                        Directory.CreateDirectory(dir);
                        string name = Path.GetFileNameWithoutExtension(shot.FilePath), ext = Path.GetExtension(shot.FilePath);
                        string target = Path.Combine(dir, name + ext);
                        for (int i = 2; File.Exists(target); i++) target = Path.Combine(dir, name + " (" + i + ")" + ext);
                        File.Move(shot.FilePath, target);
                        app.Rekey(shot, target);
                        moved++;
                    }
                    catch (Exception ex) { Errors.Log(ex, "Archiving " + shot.FilePath); }
                }
                try { File.WriteAllText(LastRunFile, DateTime.Now.ToString("o")); } catch { }
                app.Library.RequestScan(0);
                return moved;
            }
        }

        void TryAutoRun()
        {
            try
            {
                lock (app.Settings) if (!app.Settings.CleanupEnabled) return;
                if (File.Exists(LastRunFile) && File.GetLastWriteTime(LastRunFile).Date == DateTime.Today) return;
                int moved = Run();
                if (moved > 0) app.Notify(moved + " alte Screenshots wurden ins Archiv verschoben.", false);
            }
            catch (Exception ex) { Errors.Log(ex, "Automatic cleanup"); }
        }
    }
}
