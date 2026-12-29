using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Screenbook
{
    // Up to version 1.2 the app was called Screenshot Dashboard: ScreenshotDashboard.exe, with its data in
    // %APPDATA%\ScreenshotDashboard and %LOCALAPPDATA%\ScreenshotDashboard. On the first start of a newer
    // version both folders move to the new name and the exe renames itself. Runs before anything else
    // touches the data folders, so nothing has created the new ones yet.
    public static class Rename
    {
        public const string OldName = "ScreenshotDashboard";
        public const string OldExe = OldName + ".exe";
        public const string ExeName = "Screenbook.exe";

        public static void MoveData()
        {
            if (Paths.Separate) return;
            MoveData(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), OldName),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), OldName),
                     Paths.Roaming, Paths.Local);
        }

        // Separate from the folders of this user, so it can be tried on copies.
        public static bool MoveData(string roamingOld, string localOld, string roamingNew, string localNew)
        {
            var problems = new List<Exception>();
            bool roaming = Move(roamingOld, roamingNew, problems);
            bool local = Move(localOld, localNew, problems);
            if (roaming || local)
            {
                FixPaths(new DirectoryInfo(roamingNew), roamingOld, localOld, roamingNew, localNew, problems);
                FixPaths(new DirectoryInfo(localNew), roamingOld, localOld, roamingNew, localNew, problems);
            }
            // Only now: the error log itself lives in the new data folder.
            foreach (var ex in problems) Errors.Log(ex, "Moving the data to the new name");
            return roaming || local;
        }

        // Returns the renamed exe to start instead of this one, or null to go on as is.
        public static string RenameExe()
        {
            if (Packaging.IsPackaged) return null;
            try
            {
                string exe = Application.ExecutablePath;
                if (!string.Equals(Path.GetFileName(exe), OldExe, StringComparison.OrdinalIgnoreCase)) return null;
                string target = Path.Combine(Path.GetDirectoryName(exe), ExeName);
                if (File.Exists(target)) return null;
                // A running exe cannot be overwritten, but it can be renamed.
                File.Move(exe, target);
                return target;
            }
            catch (Exception ex)
            {
                // For example a write-protected folder: the app keeps working under the old file name.
                Errors.Log(ex, "Renaming the exe");
                return null;
            }
        }

        static bool Move(string from, string to, List<Exception> problems)
        {
            if (!Directory.Exists(from) || Directory.Exists(to)) return false;
            try
            {
                Directory.Move(from, to);
                return true;
            }
            catch (Exception ex) { problems.Add(ex); }
            // Something still holds a file, for example a dashboard window that is still open keeps its browser
            // profile busy. Copy instead and leave the old folder where it is, so nothing gets lost.
            Copy(new DirectoryInfo(from), to, problems);
            return true;
        }

        static void Copy(DirectoryInfo from, string to, List<Exception> problems)
        {
            Directory.CreateDirectory(to);
            foreach (var file in from.GetFiles())
            {
                try { file.CopyTo(Path.Combine(to, file.Name), false); }
                catch (Exception ex) { problems.Add(ex); }
            }
            foreach (var dir in from.GetDirectories())
            {
                if (IsCache(dir)) continue; // rebuilt on its own
                Copy(dir, Path.Combine(to, dir.Name), problems);
            }
        }

        static bool IsCache(DirectoryInfo dir)
        {
            return dir.Name.Equals("EdgeProfile", StringComparison.OrdinalIgnoreCase) ||
                   dir.Name.Equals("WindowProfile", StringComparison.OrdinalIgnoreCase) ||
                   dir.Name.Equals("thumbs", StringComparison.OrdinalIgnoreCase);
        }

        // Settings and the other JSON files keep full paths, for example the backup folder inside the old data folder.
        static void FixPaths(DirectoryInfo dir, string roamingOld, string localOld, string roamingNew, string localNew, List<Exception> problems)
        {
            if (!dir.Exists) return;
            foreach (var file in dir.GetFiles("*.json"))
            {
                try
                {
                    string text = File.ReadAllText(file.FullName);
                    string changed = Replace(Replace(text, roamingOld, roamingNew), localOld, localNew);
                    if (changed != text) File.WriteAllText(file.FullName, changed);
                }
                catch (Exception ex) { problems.Add(ex); }
            }
            foreach (var sub in dir.GetDirectories())
                if (!IsCache(sub)) FixPaths(sub, roamingOld, localOld, roamingNew, localNew, problems);
        }

        // In JSON a backslash is written twice. Only whole folder names are replaced: the old path must be
        // followed by a backslash or the end of the string.
        static string Replace(string json, string from, string to)
        {
            string a = from.Replace("\\", "\\\\"), b = to.Replace("\\", "\\\\");
            return Regex.Replace(json, Regex.Escape(a) + "(?=\\\\\\\\|\")", b.Replace("$", "$$"), RegexOptions.IgnoreCase);
        }
    }
}
