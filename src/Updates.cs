using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;

namespace ScreenshotDashboard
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

    // Looks for a newer GitHub release. Only reports; the user downloads it from the release page.
    sealed class UpdateInfo
    {
        public string Version;
        public string Url;
    }

    static class UpdateCheck
    {
        public const string Repository = "AngeloMontesano/screenshot-dashboard";
        public const string ReleasesPage = "https://github.com/" + Repository + "/releases/latest";
        const string LatestApi = "https://api.github.com/repos/" + Repository + "/releases/latest";

        // Returns null when there is no newer release or the check failed (offline, rate limit, no release yet).
        public static UpdateInfo FindNewer(Version current)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var request = (HttpWebRequest)WebRequest.Create(LatestApi);
                request.UserAgent = "ScreenshotDashboard/" + current;
                request.Accept = "application/vnd.github+json";
                request.Timeout = 15000;
                request.ReadWriteTimeout = 15000;
                string body;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new System.IO.StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    body = reader.ReadToEnd();

                var release = Json.Parse(body) as IDictionary<string, object>;
                if (release == null) return null;
                if (Json.Get(release, "draft") is bool && (bool)Json.Get(release, "draft")) return null;
                if (Json.Get(release, "prerelease") is bool && (bool)Json.Get(release, "prerelease")) return null;

                string tag = Json.Str(release, "tag_name").TrimStart('v', 'V');
                Version latest;
                if (!System.Version.TryParse(tag, out latest)) return null;
                if (Normalize(latest) <= Normalize(current)) return null;

                string url = Json.Str(release, "html_url");
                if (!url.StartsWith("https://github.com/" + Repository + "/", StringComparison.OrdinalIgnoreCase)) url = ReleasesPage;
                return new UpdateInfo { Version = tag, Url = url };
            }
            catch (Exception ex)
            {
                Errors.Log(ex, "Update check");
                return null;
            }
        }

        static Version Normalize(Version v)
        {
            return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
        }

        public static void OpenPage(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { Errors.Log(ex, "Opening release page"); }
        }
    }
}
