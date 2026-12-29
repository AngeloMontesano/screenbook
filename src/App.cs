using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Screenbook")]
[assembly: System.Reflection.AssemblyProduct("Screenbook")]
[assembly: System.Reflection.AssemblyDescription("Screenshots aufnehmen, bearbeiten, durchsuchen und verwalten")]
[assembly: System.Reflection.AssemblyCompany("Angelo Montesano")]
[assembly: System.Reflection.AssemblyCopyright("© 2026 Angelo Montesano")]
// AssemblyVersion lives in Version.cs so release builds can stamp it from the git tag.

namespace Screenbook
{
    static class Program
    {
        static Mutex instance;

        // Lets the freshly installed exe start as the only instance while this one is still shutting down.
        public static void ReleaseInstance()
        {
            try { if (instance != null) instance.ReleaseMutex(); } catch { }
            instance = null;
        }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--export-icon")
            {
                File.WriteAllBytes(args[1], AppIcon.CreateIco());
                return 0;
            }
            if (args.Length == 2 && args[0] == "--export-logos")
            {
                // PNG logos for the Store package (packaging\make-msix.ps1).
                Directory.CreateDirectory(args[1]);
                var sizes = new Dictionary<string, int> { { "Square44x44Logo", 44 }, { "Square150x150Logo", 150 }, { "StoreLogo", 50 } };
                foreach (var kv in sizes)
                    using (Bitmap bmp = AppIcon.Draw(kv.Value))
                        bmp.Save(Path.Combine(args[1], kv.Key + ".png"), ImageFormat.Png);
                return 0;
            }

            bool firstInstance;
            // The name stays from the time the app was called Screenshot Dashboard: an older version that is still
            // running must keep a newer one from starting, or both would use the data folders at once.
            string mutexName = "ScreenshotDashboard.SingleInstance" +
                (Paths.Separate ? "." + Paths.Profile.ToLowerInvariant().GetHashCode().ToString("x") : "");
            using (var mutex = new Mutex(true, mutexName, out firstInstance))
            {
                instance = firstInstance ? mutex : null;
                if (!firstInstance)
                {
                    App.SignalRunningInstance();
                    return 0;
                }

                Rename.MoveData();
                string renamed = Rename.RenameExe();
                if (renamed != null)
                {
                    // Start again under the new file name, so autostart and shortcuts can point at it.
                    ReleaseInstance();
                    try
                    {
                        Process.Start(new ProcessStartInfo(renamed, string.Join(" ", args.Select(a => "\"" + a + "\""))) { UseShellExecute = false });
                        return 0;
                    }
                    catch (Exception ex) { Errors.Log(ex, "Starting the renamed exe"); }
                    instance = mutex.WaitOne(0) ? mutex : null;
                }

                TaskbarIdentity.ForProcess();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => App.ReportError(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => App.ReportError(e.ExceptionObject as Exception);

                try
                {
                    Application.Run(new App(args.Contains("--tray") || Packaging.LooksLikeLogonStart()));
                }
                catch (Exception ex)
                {
                    App.ReportError(ex);
                    return 1;
                }
                GC.KeepAlive(mutex);
            }
            return 0;
        }
    }

    public sealed class SettingsRequest
    {
        public AppSettings Settings { get; set; }
        public bool? StartWithWindows { get; set; } // null: not changed in the dialog
    }

    public sealed class App : ApplicationContext
    {
        public const string WindowTitle = "Screenbook";
        // Title bar of the dashboard window; must be the <title> of web\index.html, the window is found by it.
        public const string WindowCaption = "Screenbook – The Screenshot Library";
        public const string Developer = "A. Montesano";

        public static string VersionText
        {
            get
            {
                var v = typeof(App).Assembly.GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }

        public Dictionary<string, object> AboutPayload()
        {
            string exe = Application.ExecutablePath;
            return new Dictionary<string, object>
            {
                { "name", WindowTitle },
                { "version", VersionText },
                { "built", File.GetLastWriteTime(exe).ToString("dd.MM.yyyy HH:mm") },
                { "developer", Developer },
                { "exe", exe },
                { "settingsFolder", Paths.Roaming },
                { "dataFolder", Paths.Local },
                { "runtime", ".NET Framework " + Environment.Version },
                { "os", Environment.OSVersion.VersionString }
            };
        }

        public readonly AppSettings Settings;
        public readonly Library Library;
        public readonly OcrIndex OcrIndex;
        public readonly OcrService Ocr;
        public readonly OcrWorker OcrWorker;
        public readonly Server Server;
        public readonly BackupService Backup;
        public readonly CaptureLog CaptureLog = new CaptureLog();
        public readonly CaptureService Capture;
        public readonly EditStore Edits;
        public readonly NoteStore Notes = new NoteStore();
        public readonly UiPrefs UiPrefs = new UiPrefs();
        public readonly CleanupService Cleanup;
        public readonly DuplicateFinder Duplicates;

        readonly HotkeyManager hotkeys;
        Dictionary<string, string> hotkeyErrors = new Dictionary<string, string>();
        readonly Control invoker;
        readonly NotifyIcon tray;
        readonly System.Windows.Forms.Timer tooltipTimer;
        readonly object pendingLock = new object();
        ToolStripMenuItem autoOcrItem, autostartItem;
        string pendingAction;

        // The running instance, for windows that are not handed the app (PinWindow).
        public static App Current { get; private set; }

        public App(bool startedByWindows)
        {
            Current = this;
            Directory.CreateDirectory(Paths.Roaming);
            Directory.CreateDirectory(Paths.Local);

            invoker = new Control();
            invoker.CreateControl();

            Settings = AppSettings.Load();
            L.Set(Settings.Language);
            if (!File.Exists(Paths.Settings)) Settings.Save();
            if (!Packaging.IsPackaged && !Paths.Separate)
            {
                if (Autostart.IsEnabled()) Autostart.Set(true);
                string exePath = Application.ExecutablePath;
                System.Threading.ThreadPool.QueueUserWorkItem(delegate { ShortcutRepair.Run(exePath); UpdateCheck.RemoveOldFiles(exePath); });
            }

            ThreadPool.QueueUserWorkItem(delegate { RemoveOldEdgeProfile(); });

            OcrIndex = new OcrIndex();
            OcrIndex.Load();
            Ocr = new OcrService();
            Ocr.SetMode(Settings.OcrLanguage);
            CaptureLog.Load();
            Notes.Load();
            UiPrefs.Load();
            Library = new Library { CaptureLog = CaptureLog };
            Edits = new EditStore(this);
            Library.IsEdited = Edits.IsEdited;
            OcrWorker = new OcrWorker(Library, OcrIndex, Ocr) { AutoEnabled = Settings.AutoOcr };
            Library.Changed += OcrWorker.Wake;

            Server = new Server(this);
            Server.Start();
            File.WriteAllText(Paths.Instance, Json.Serialize(new Dictionary<string, object>
            {
                { "port", Server.Port }, { "token", Server.Token }
            }));

            Capture = new CaptureService(this);
            hotkeys = new HotkeyManager();
            hotkeys.Pressed += action => Capture.Start(action, true, false);

            tray = CreateTray();
            RegisterHotkeys(true);
            Library.Configure(Settings);
            OcrWorker.Start();
            Backup = new BackupService(this);
            Cleanup = new CleanupService(this);
            Duplicates = new DuplicateFinder(this);

            tooltipTimer = new System.Windows.Forms.Timer { Interval = 2000 };
            tooltipTimer.Tick += delegate { UpdateTooltip(); };
            tooltipTimer.Start();

            if (!startedByWindows || Settings.OpenWindowOnStart) ShowWindow(null);
            ScheduleUpdateCheck();
        }

        // --- Updates ----------------------------------------------------------

        ToolStripMenuItem updateItem;
        UpdateInfo availableUpdate;
        System.Threading.Timer updateTimer;
        int installing;

        static Version CurrentVersion { get { return typeof(App).Assembly.GetName().Version; } }

        // Store installs are updated by the Store. Direct downloads ask GitHub a minute after start and then
        // once a day, unless the user switched that off; "check now" works either way.
        void ScheduleUpdateCheck()
        {
            if (Packaging.IsPackaged) return;
            updateTimer = new System.Threading.Timer(delegate
            {
                bool auto;
                lock (Settings) auto = Settings.AutoUpdateCheck;
                if (!auto) return;
                UpdateResult result = UpdateCheck.Check(CurrentVersion);
                if (result.Newer == null) return;
                bool known = availableUpdate != null && availableUpdate.Version == result.Newer.Version;
                try { invoker.BeginInvoke(new Action(() => ShowUpdate(result.Newer, !known))); }
                catch (InvalidOperationException) { } // app is closing
            }, null, TimeSpan.FromMinutes(1), TimeSpan.FromHours(24));
        }

        void ShowUpdate(UpdateInfo update, bool announce)
        {
            availableUpdate = update;
            RefreshUpdateItem();
            if (!announce) return;
            tray.BalloonTipTitle = WindowTitle;
            tray.BalloonTipText = L.F("Version {0} ist verfügbar. Klicken, um das Update zu installieren.", update.Version);
            tray.BalloonTipIcon = ToolTipIcon.Info;
            tray.ShowBalloonTip(10000);
        }

        void RefreshUpdateItem()
        {
            if (updateItem == null) return;
            updateItem.Text = availableUpdate != null
                ? L.F("Update auf Version {0} installieren...", availableUpdate.Version)
                : L.T("Nach Updates suchen");
            updateItem.Visible = !Packaging.IsPackaged;
        }

        // Asked from the settings dialog: always answers, also when nothing new was found.
        public Dictionary<string, object> UpdatePayload(bool checkNow)
        {
            string error = null;
            if (checkNow && !Packaging.IsPackaged)
            {
                UpdateResult result = UpdateCheck.Check(CurrentVersion);
                error = result.Error;
                if (result.Newer != null) invoker.Invoke(new Action(() => ShowUpdate(result.Newer, false)));
                else if (error == null) invoker.Invoke(new Action(() => { availableUpdate = null; RefreshUpdateItem(); }));
            }
            UpdateInfo update = availableUpdate;
            return new Dictionary<string, object>
            {
                { "current", VersionText },
                { "packaged", Packaging.IsPackaged },
                { "available", update != null },
                { "latest", update == null ? null : update.Version },
                { "url", update == null ? UpdateCheck.ReleasesPage : update.Url },
                { "canInstall", update != null && update.ExeUrl != null && update.ShaUrl != null },
                { "error", error }
            };
        }

        // Tray: with an update known the entry installs it, otherwise it checks and reports.
        void UpdateFromTray()
        {
            if (availableUpdate != null) { ConfirmAndInstall(); return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateResult result = UpdateCheck.Check(CurrentVersion);
                try
                {
                    invoker.BeginInvoke(new Action(() =>
                    {
                        if (result.Newer != null) ShowUpdate(result.Newer, true);
                        else if (result.Error != null) Notify(L.F("Die Update-Prüfung ist fehlgeschlagen: {0}", result.Error), true);
                        else Notify(L.F("Screenbook ist aktuell (Version {0}).", VersionText), false);
                    }));
                }
                catch (InvalidOperationException) { }
            });
        }

        void ConfirmAndInstall()
        {
            UpdateInfo update = availableUpdate;
            if (update == null) return;
            if (update.ExeUrl == null || update.ShaUrl == null) { UpdateCheck.OpenPage(update.Url); return; }
            string question = L.English
                ? "Install version " + update.Version + " now? Screenbook restarts afterwards."
                : "Version " + update.Version + " jetzt installieren? Screenbook startet danach neu.";
            if (MessageBox.Show(question, WindowTitle, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { InstallUpdate(); }
                catch (Exception ex)
                {
                    Errors.Log(ex, "Installing update");
                    try { invoker.BeginInvoke(new Action(() => Notify(L.F("Das Update konnte nicht installiert werden: {0}", Errors.Message(ex)), true))); }
                    catch (InvalidOperationException) { }
                }
            });
        }

        // Downloads and verifies the new exe, swaps it in and restarts. Throws with a readable message on failure;
        // the running version stays untouched in that case.
        public void InstallUpdate()
        {
            if (Interlocked.Exchange(ref installing, 1) == 1) return;
            try
            {
                UpdateInfo update = availableUpdate;
                string exe = Application.ExecutablePath;
                invoker.BeginInvoke(new Action(() => Notify(L.F("Update auf Version {0} wird heruntergeladen...", update == null ? "" : update.Version), false)));
                UpdateCheck.Install(update, CurrentVersion, exe);
                invoker.BeginInvoke(new Action(() =>
                {
                    ExitApp();
                    Program.ReleaseInstance();
                    try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false }); }
                    catch (Exception ex) { Errors.Log(ex, "Restart after update"); }
                }));
            }
            finally { Interlocked.Exchange(ref installing, 0); }
        }
        // --- Tray -------------------------------------------------------------

        readonly Dictionary<string, ToolStripMenuItem> captureItems = new Dictionary<string, ToolStripMenuItem>();

        // Built again when the language changes.
        ContextMenuStrip BuildMenu()
        {
            captureItems.Clear();
            var menu = new ContextMenuStrip();
            var labels = new Dictionary<string, string>
            {
                { "region", L.T("Bereich aufnehmen") }, { "window", L.T("Fenster aufnehmen") }, { "fullscreen", L.T("Bildschirm aufnehmen") },
                { "scrolling", L.T("Scrollendes Fenster aufnehmen") }, { "delayed", L.T("Zeitverzögert aufnehmen") },
                { "text", L.T("Text aufnehmen (OCR)") }, { "clicks", L.T("Klickfolge aufnehmen") }, { "gif", L.T("Bildschirmvideo (GIF) aufnehmen") }
            };
            foreach (var kv in labels)
            {
                string mode = kv.Key;
                var item = new ToolStripMenuItem(kv.Value, null, delegate { StartCapture(mode, false); });
                captureItems[mode] = item;
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());

            var open = new ToolStripMenuItem(L.T("Screenbook öffnen"), null, delegate { ShowWindow(null); });
            open.Font = new Font(open.Font, FontStyle.Bold);
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripMenuItem(L.T("Einstellungen..."), null, delegate { ShowWindow("settings"); }));
            menu.Items.Add(new ToolStripMenuItem(L.T("Hilfe und Info"), null, delegate { ShowWindow("help"); }));
            menu.Items.Add(new ToolStripMenuItem(L.T("Quellen neu einlesen"), null, delegate { Library.RequestScan(0); }));
            menu.Items.Add(new ToolStripMenuItem(L.T("Jetzt sichern (Backup)"), null, delegate { BackupFromTray(); }));
            menu.Items.Add(new ToolStripSeparator());
            autoOcrItem = new ToolStripMenuItem(L.T("Text automatisch erkennen (OCR)"), null, delegate { SetAutoOcr(!Settings.AutoOcr); });
            menu.Items.Add(autoOcrItem);
            autostartItem = new ToolStripMenuItem(L.T("Mit Windows starten"), null, delegate { ToggleAutostart(); });
            menu.Items.Add(autostartItem);
            menu.Items.Add(new ToolStripSeparator());
            updateItem = new ToolStripMenuItem(L.T("Nach Updates suchen"), null, delegate { UpdateFromTray(); });
            RefreshUpdateItem();
            menu.Items.Add(updateItem);
            menu.Items.Add(new ToolStripMenuItem(L.T("Beenden"), null, delegate { ExitApp(); }));
            menu.Opening += delegate
            {
                captureItems["clicks"].Text = clickRecorder != null && clickRecorder.Running ? L.T("Klickfolge beenden") : L.T("Klickfolge aufnehmen");
                captureItems["gif"].Text = Capture.GifRunning ? L.T("GIF-Aufnahme beenden") : L.T("Bildschirmvideo (GIF) aufnehmen");
                autoOcrItem.Checked = Settings.AutoOcr;
                autostartItem.Checked = Autostart.IsEnabled();
            };
            return menu;
        }

        NotifyIcon CreateTray()
        {
            var menu = BuildMenu();

            var icon = new NotifyIcon
            {
                Icon = AppIcon.ForTray(),
                Text = WindowTitle,
                ContextMenuStrip = menu,
                Visible = true
            };
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowWindow(null); };
            icon.BalloonTipClicked += delegate { if (availableUpdate != null) ConfirmAndInstall(); };
            return icon;
        }

        void ToggleAutostart()
        {
            if (Autostart.Set(!Autostart.IsEnabled())) return;
            Notify(L.T("Windows lässt die Änderung hier nicht zu. Bitte in den Windows-Einstellungen unter Autostart umschalten."), false);
            Autostart.OpenWindowsSettings();
        }

        // Tray menu clicks happen on the UI thread; the menu must close before the screen is frozen.
        public void StartCapture(string mode, bool fromDashboard)
        {
            if (Array.IndexOf(CaptureService.Modes, mode) < 0) throw new ArgumentException(L.T("Unbekannter Aufnahmemodus"));
            invoker.BeginInvoke(new Action(async () =>
            {
                await System.Threading.Tasks.Task.Delay(fromDashboard ? 0 : 250);
                Capture.Start(mode, false, fromDashboard);
            }));
        }

        void RegisterHotkeys(bool notifyConflicts)
        {
            Dictionary<string, string> map;
            lock (Settings) map = new Dictionary<string, string>(Settings.Hotkeys);
            hotkeyErrors = hotkeys.Register(map);
            foreach (var kv in captureItems)
            {
                string combo;
                map.TryGetValue(kv.Key, out combo);
                kv.Value.ShortcutKeyDisplayString = string.IsNullOrEmpty(combo) ? "" :
                    L.Keys(combo) + (hotkeyErrors.ContainsKey(kv.Key) ? L.T(" (belegt)") : "");
            }
            if (notifyConflicts && hotkeyErrors.Count > 0)
                Notify(L.T("Einige Aufnahme-Tastenkürzel sind schon von einem anderen Programm belegt (z. B. einem anderen Screenshot-Tool). ") +
                       L.T("In den Einstellungen ändern oder die Kürzel im anderen Programm abschalten."), false);
        }

        ClickRecorder clickRecorder;

        // Runs on the UI thread. Starting while a recording runs finishes it (same hotkey / menu entry).
        public void ToggleClickRecording()
        {
            if (clickRecorder != null && clickRecorder.Running)
            {
                clickRecorder.Finish();
                return;
            }
            var recorder = new ClickRecorder(this);
            try
            {
                recorder.Start();
                clickRecorder = recorder;
            }
            catch (Exception ex)
            {
                Errors.Log(ex, "Click recording");
                Notify(Errors.Message(ex), true);
            }
        }

        internal void ClickRecordingEnded(ClickRecorder recorder)
        {
            if (clickRecorder == recorder) clickRecorder = null;
        }

        // A moved file gets a new id (it is derived from the path); carry all user data over.
        public void Rekey(Shot shot, string newPath)
        {
            string newId = Library.IdForPath(newPath);
            OcrIndex.Rename(shot.Id, newId);
            Notes.Rename(shot.Id, newId);
            CaptureLog.Move(shot.FilePath, newPath);
            try { Edits.Rename(shot.Id, newId); } catch (Exception ex) { Errors.Log(ex, "Moving edit data"); }
        }

        // Thread-safe copy of the default copy effects.
        public EffectSettings CopyEffects
        {
            get { lock (Settings) return Settings.Effects.Copy(); }
        }

        public void SetEffects(EffectSettings fx)
        {
            fx.Normalize();
            lock (Settings)
            {
                Settings.Effects = fx;
                Settings.Save();
            }
        }

        // The effects an image gets when it is copied. Files never carry them, except images saved by an
        // older editor (document version 1) with effects on: those are baked in and copied as they are.
        public EffectSettings EffectsFor(string id)
        {
            if (id == null || !Edits.IsEdited(id)) return CopyEffects;
            Dictionary<string, object> doc = null;
            try
            {
                string json = Edits.LoadDoc(id);
                if (json != null) doc = Json.Deserialize<Dictionary<string, object>>(json);
            }
            catch (Exception ex) { Errors.Log(ex, "Reading edit document"); }
            if (doc == null) return CopyEffects;
            var frame = Json.Get(doc, "frame") as Dictionary<string, object>;
            Func<string, bool> on = key => frame != null && Json.Str(frame, key) == "True";
            bool anyOn = on("shadow") || on("rounded") || on("border") || on("torn");
            if (Json.Num(doc, "version") < 2) return anyOn ? null : CopyEffects;
            if (frame == null) return CopyEffects;   // never chose effects in the editor: the default
            var fx = new EffectSettings
            {
                Shadow = on("shadow"), ShadowStyle = Json.Str(frame, "shadowStyle"),
                Rounded = on("rounded"), Border = on("border"), Torn = on("torn")
            };
            fx.Normalize();
            return fx;
        }

        // The clipboard needs the STA UI thread; errors reach the caller.
        public void CopyFileToClipboard(string path, string id)
        {
            var fx = EffectsFor(id);
            invoker.Invoke(new Action(() => ImageEffects.CopyFileToClipboard(path, fx)));
        }

        // Runs on the UI thread and waits; COM automation and windows must live there.
        public void OnUi(Action action)
        {
            invoker.Invoke(action);
        }

        public void SuspendHotkeys(bool suspend)
        {
            invoker.Invoke(new Action(() =>
            {
                if (suspend) hotkeys.Register(new Dictionary<string, string>());
                else RegisterHotkeys(false);
            }));
        }

        public void Notify(string message, bool error)
        {
            if (tray == null) return;
            tray.ShowBalloonTip(error ? 6000 : 5000, WindowTitle, message, error ? ToolTipIcon.Error : ToolTipIcon.Info);
        }

        // Captures must show up in the library, so their folder has to be a source.
        public void EnsureFolderSource(string folder)
        {
            string full = Path.GetFullPath(folder).TrimEnd('\\');
            lock (Settings)
            {
                foreach (var f in Settings.Folders)
                {
                    string root = Path.GetFullPath(f.Path).TrimEnd('\\');
                    bool covered = string.Equals(root, full, StringComparison.OrdinalIgnoreCase) ||
                        (f.Recursive && full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase));
                    if (covered)
                    {
                        if (f.Enabled) return;
                        f.Enabled = true;
                        Settings.Save();
                        Library.Configure(Settings);
                        return;
                    }
                }
                Settings.Folders.Add(new FolderSource { Path = folder });
                Settings.Normalize();
                Settings.Save();
            }
            Library.Configure(Settings);
        }

        void UpdateTooltip()
        {
            string text = WindowTitle + "\n" + Library.Snapshot().Count + " Screenshots";
            if (OcrWorker.Running) text += L.T("\nTexterkennung ") + OcrWorker.Done + "/" + OcrWorker.Total;
            else if (Library.Scanning) text += L.T("\nQuellen werden eingelesen...");
            tray.Text = text.Length > 63 ? text.Substring(0, 63) : text;
        }

        void SetAutoOcr(bool enabled)
        {
            lock (Settings)
            {
                Settings.AutoOcr = enabled;
                Settings.Save();
            }
            OcrWorker.AutoEnabled = enabled;
            OcrWorker.Wake();
        }

        void ExitApp()
        {
            tooltipTimer.Stop();
            if (updateTimer != null) updateTimer.Dispose();
            hotkeys.Dispose();
            tray.Visible = false;
            tray.Dispose();
            OcrWorker.Stop();
            OcrIndex.Flush();
            Server.Stop();
            IntPtr window = Native.FindAppWindow(WindowCaption);
            if (window != IntPtr.Zero) Native.Close(window);
            try { File.Delete(Paths.Instance); } catch { }
            ExitThread();
        }

        // --- Window -----------------------------------------------------------

        public void ShowWindow(string action)
        {
            if (action != null) lock (pendingLock) pendingAction = action;
            invoker.BeginInvoke(new Action(OpenOrFocusWindow));
        }

        // Without these switches Edge signs the profile in with the Windows account, synchronises it and installs
        // that account's extensions. The last two keep the profile small.
        const string EdgeSwitches = "--no-first-run --no-default-browser-check --disable-sync --disable-extensions " +
            "--disable-features=msImplicitSignin --disable-component-update --disk-cache-size=52428800";

        // Fails while a window of the old version is still open; the next start tries again.
        static void RemoveOldEdgeProfile()
        {
            try { if (Directory.Exists(Paths.OldEdgeProfile)) Directory.Delete(Paths.OldEdgeProfile, true); }
            catch (Exception ex) { Errors.Log(ex, "Removing the old window profile"); }
        }

        void OpenOrFocusWindow()
        {
            IntPtr existing = Native.FindAppWindow(WindowCaption);
            if (existing != IntPtr.Zero)
            {
                TaskbarIdentity.Apply(existing, Application.ExecutablePath, WindowTitle);
                Native.Focus(existing);
                return;
            }
            WatchForNewWindow();

            string url = Server.BaseUrl + "?t=" + Server.Token;
            string edge = FindEdge();
            try
            {
                if (edge == null)
                {
                    Process.Start(url);
                    return;
                }
                Directory.CreateDirectory(Paths.EdgeProfile);
                Process.Start(new ProcessStartInfo(edge,
                    "--app=\"" + url + "\" --user-data-dir=\"" + Paths.EdgeProfile + "\" " +
                    "--window-size=1320,860 " + EdgeSwitches)
                { UseShellExecute = false });
            }
            catch (Exception ex) { ReportError(ex); }
        }

        // Edge needs a moment to create the window; give it our taskbar identity as soon as it shows up.
        void WatchForNewWindow()
        {
            int tries = 0;
            var timer = new System.Windows.Forms.Timer { Interval = 150 };
            timer.Tick += delegate
            {
                IntPtr hwnd = Native.FindAppWindow(WindowCaption);
                if (hwnd != IntPtr.Zero) TaskbarIdentity.Apply(hwnd, Application.ExecutablePath, WindowTitle);
                if (hwnd != IntPtr.Zero || ++tries > 100)
                {
                    timer.Stop();
                    timer.Dispose();
                }
            };
            timer.Start();
        }

        static string FindEdge()
        {
            var candidates = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            };
            foreach (string root in candidates)
            {
                if (string.IsNullOrEmpty(root)) continue;
                string path = Path.Combine(root, "Microsoft", "Edge", "Application", "msedge.exe");
                if (File.Exists(path)) return path;
            }
            return null;
        }

        public string PickFolder(string initial)
        {
            IntPtr owner = Native.FindAppWindow(WindowCaption);
            return (string)invoker.Invoke(new Func<string>(() => FolderPicker.Show(owner, initial)));
        }

        // --- API payloads -----------------------------------------------------

        public object LibraryPayload()
        {
            var shots = Library.Snapshot();
            var entries = new List<Dictionary<string, object>>(shots.Count);
            foreach (var s in shots)
            {
                entries.Add(new Dictionary<string, object>
                {
                    { "id", s.Id },
                    { "source", s.Source },
                    { "sourceName", s.SourceName },
                    { "captureTime", s.CaptureTime == DateTime.MinValue ? "" : s.CaptureTime.ToString("yyyy-MM-dd'T'HH:mm:ss") },
                    { "filePath", s.FilePath },
                    { "title", s.Title },
                    { "captureMode", s.CaptureMode },
                    { "width", s.Width },
                    { "height", s.Height },
                    { "fileSizeBytes", s.FileSizeBytes },
                    { "metaData", s.MetaData },
                    { "edited", Edits.IsEdited(s.Id) },
                    { "note", Notes.Get(s.Id) },
                    { "fav", Notes.IsFavorite(s.Id) },
                    { "tags", Notes.Tags(s.Id) },
                    { "rev", Edits.Revision(s.Id) }
                });
            }
            return new Dictionary<string, object>
            {
                { "entries", entries }, { "sources", Library.Sources() }, { "version", Library.Version }
            };
        }

        public object StatePayload()
        {
            string action;
            lock (pendingLock)
            {
                action = pendingAction;
                pendingAction = null;
            }
            return new Dictionary<string, object>
            {
                { "version", Library.Version },
                { "ocrVersion", OcrIndex.Version },
                { "scanning", Library.Scanning },
                { "pendingAction", action },
                { "ocr", new Dictionary<string, object>
                    {
                        { "running", OcrWorker.Running },
                        { "done", OcrWorker.Done },
                        { "total", OcrWorker.Total },
                        { "failures", OcrWorker.Failures },
                        { "current", OcrWorker.Current },
                        { "auto", OcrWorker.AutoEnabled },
                        { "available", Ocr.IsAvailable },
                        { "language", Ocr.Language },
                        { "error", Ocr.Error }
                    }
                }
            };
        }

        public object SettingsPayload()
        {
            bool autostartOn, autostartLocked;
            Autostart.Read(out autostartOn, out autostartLocked);
            lock (Settings)
            {
                return new Dictionary<string, object>
                {
                    { "settings", Settings },
                    { "startWithWindows", autostartOn },
                    { "startLocked", autostartLocked },
                    { "ocrLanguage", Ocr.Language },
                    { "ocrLanguages", Ocr.Languages.Select(l => new Dictionary<string, object> { { "tag", l.Key }, { "name", l.Value } }).ToList() },
                    { "ocrError", Ocr.Error },
                    { "hotkeyErrors", hotkeyErrors },
                    { "packaged", Packaging.IsPackaged },
                    { "version", VersionText }
                };
            }
        }

        public void SaveSettings(string body)
        {
            var request = Json.Deserialize<SettingsRequest>(body);
            if (request == null || request.Settings == null) throw new ArgumentException(L.T("Ungültige Einstellungen"));
            ApplySettings(request.Settings, request.StartWithWindows);
        }

        public void ApplySettings(AppSettings incoming, bool? startWithWindows)
        {
            incoming.Normalize();
            lock (Settings)
            {
                Settings.Folders = incoming.Folders;
                Settings.AutoOcr = incoming.AutoOcr;
                Settings.OcrLanguage = incoming.OcrLanguage;
                Settings.OpenWindowOnStart = incoming.OpenWindowOnStart;
                Settings.BackupEnabled = incoming.BackupEnabled;
                Settings.BackupFolder = incoming.BackupFolder;
                Settings.BackupKeep = incoming.BackupKeep;
                Settings.CaptureFolder = incoming.CaptureFolder;
                Settings.CaptureFormat = incoming.CaptureFormat;
                Settings.CaptureToClipboard = incoming.CaptureToClipboard;
                Settings.CapturePreview = incoming.CapturePreview;
                Settings.CaptureDelay = incoming.CaptureDelay;
                Settings.Hotkeys = incoming.Hotkeys;
                Settings.CleanupEnabled = incoming.CleanupEnabled;
                Settings.CleanupDays = incoming.CleanupDays;
                Settings.CleanupFolder = incoming.CleanupFolder;
                Settings.AutoUpdateCheck = incoming.AutoUpdateCheck;
                Settings.Language = incoming.Language;
                Settings.Effects = incoming.Effects;
                Settings.Save();
            }
            bool languageChanged = L.Code != Settings.Language;
            L.Set(Settings.Language);
            invoker.Invoke(new Action(() =>
            {
                if (languageChanged)
                {
                    var old = tray.ContextMenuStrip;
                    tray.ContextMenuStrip = BuildMenu();
                    if (old != null) old.Dispose();
                }
                RegisterHotkeys(false);
            }));
            if (startWithWindows.HasValue && !Paths.Separate) Autostart.Set(startWithWindows.Value);
            OcrWorker.AutoEnabled = Settings.AutoOcr;
            Ocr.SetMode(Settings.OcrLanguage);
            OcrWorker.Wake();
            Library.Configure(Settings);
        }

        void BackupFromTray()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var info = Backup.Create("manual");
                    tray.ShowBalloonTip(3000, WindowTitle, L.T("Backup gespeichert: ") + info["name"], ToolTipIcon.Info);
                }
                catch (Exception ex)
                {
                    Errors.Log(ex, "Backup");
                    tray.ShowBalloonTip(5000, WindowTitle, L.T("Backup fehlgeschlagen: ") + Errors.Message(ex), ToolTipIcon.Error);
                }
            });
        }

        // --- Errors / second instance -------------------------------------------

        public static void ReportError(Exception ex)
        {
            Errors.Log(ex);
            MessageBox.Show(ex == null ? L.T("Unbekannter Fehler") : Errors.Message(ex), WindowTitle,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        public static void SignalRunningInstance()
        {
            try
            {
                var info = Json.Parse(File.ReadAllText(Paths.Instance)) as Dictionary<string, object>;
                using (var client = new WebClient())
                {
                    client.Proxy = null;
                    client.Headers["X-Token"] = Json.Str(info, "token");
                    client.Headers[HttpRequestHeader.ContentType] = "application/json";
                    client.UploadString("http://localhost:" + Json.Num(info, "port") + "/api/show_window", "{}");
                }
            }
            catch (Exception ex)
            {
                Errors.Log(ex, "Signal running instance");
                MessageBox.Show(L.T("Screenbook läuft bereits. Das Symbol ist im Infobereich der Taskleiste."),
                    WindowTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }

    static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "Screenbook";
        const string OldValueName = Rename.OldName; // up to version 1.2

        // Inside a Store package the Run key is virtualised and ignored by Windows; the StartupTask is used instead.
        public static bool IsEnabled()
        {
            if (Packaging.IsPackaged) return StoreStartup.IsOn(StoreStartup.Read());
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && (key.GetValue(ValueName) != null || key.GetValue(OldValueName) != null);
        }

        // locked: only the Windows settings can change it.
        public static void Read(out bool enabled, out bool locked)
        {
            locked = false;
            if (!Packaging.IsPackaged) { enabled = IsEnabled(); return; }
            StoreStartup.State state = StoreStartup.Read();
            enabled = StoreStartup.IsOn(state);
            locked = StoreStartup.IsLocked(state);
        }

        public static void OpenWindowsSettings() { UpdateCheck.OpenPage("ms-settings:startupapps"); }

        // False when Windows did not accept the change.
        public static bool Set(bool enabled)
        {
            if (Packaging.IsPackaged) return StoreStartup.IsOn(StoreStartup.Set(enabled)) == enabled;
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled) key.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" --tray");
                else if (key.GetValue(ValueName) != null) key.DeleteValue(ValueName, false);
                if (key.GetValue(OldValueName) != null) key.DeleteValue(OldValueName, false);
            }
            return true;
        }
    }

    static class AppIcon
    {
        static readonly Color GradientStart = Color.FromArgb(124, 92, 255);
        static readonly Color GradientEnd = Color.FromArgb(14, 165, 233);

        // Viewfinder corners around a small picture: reads as "screenshot" down to 16 px.
        public static Bitmap Draw(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                float s = size;
                bool tiny = size <= 20;

                var bg = new RectangleF(s * 0.02f, s * 0.02f, s * 0.96f, s * 0.96f);
                using (var path = RoundedRect(bg, s * 0.24f))
                {
                    using (var brush = new LinearGradientBrush(bg, GradientStart, GradientEnd, 45f))
                        g.FillPath(brush, path);
                    if (!tiny)
                    {
                        var shine = new RectangleF(bg.X, bg.Y, bg.Width, bg.Height * 0.55f);
                        // Brush rect extends past the fill so the gradient does not wrap back at the bottom edge.
                        var brushRect = new RectangleF(shine.X, shine.Y - 1, shine.Width, shine.Height + 4);
                        using (var brush = new LinearGradientBrush(brushRect, Color.FromArgb(60, Color.White), Color.FromArgb(0, Color.White), 90f))
                        {
                            g.SetClip(path);
                            g.FillRectangle(brush, shine);
                            g.ResetClip();
                        }
                    }
                }

                // Corner brackets
                float inset = s * (tiny ? 0.2f : 0.19f);
                float arm = s * (tiny ? 0.22f : 0.19f);
                float far = s - inset;
                using (var pen = new Pen(Color.White, Math.Max(1.6f, s * (tiny ? 0.1f : 0.075f))))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new[] { new PointF(inset, inset + arm), new PointF(inset, inset), new PointF(inset + arm, inset) });
                    g.DrawLines(pen, new[] { new PointF(far - arm, inset), new PointF(far, inset), new PointF(far, inset + arm) });
                    g.DrawLines(pen, new[] { new PointF(far, far - arm), new PointF(far, far), new PointF(far - arm, far) });
                    g.DrawLines(pen, new[] { new PointF(inset + arm, far), new PointF(inset, far), new PointF(inset, far - arm) });
                }

                if (tiny)
                {
                    using (var white = new SolidBrush(Color.White))
                        g.FillEllipse(white, s * 0.38f, s * 0.38f, s * 0.24f, s * 0.24f);
                    return bmp;
                }

                // Picture card in the middle
                var card = new RectangleF(s * 0.32f, s * 0.35f, s * 0.36f, s * 0.3f);
                if (size >= 48)
                {
                    var shadow = new RectangleF(card.X, card.Y + s * 0.02f, card.Width, card.Height);
                    using (var path = RoundedRect(shadow, s * 0.05f))
                    using (var brush = new SolidBrush(Color.FromArgb(45, 20, 20, 60)))
                        g.FillPath(brush, path);
                }
                using (var path = RoundedRect(card, s * 0.05f))
                using (var white = new SolidBrush(Color.White))
                    g.FillPath(white, path);

                using (var brush = new LinearGradientBrush(card, GradientStart, GradientEnd, 45f))
                {
                    g.FillEllipse(brush, card.X + card.Width * 0.62f, card.Y + card.Height * 0.16f,
                        card.Width * 0.2f, card.Width * 0.2f);
                    g.FillPolygon(brush, new[]
                    {
                        new PointF(card.X + card.Width * 0.1f, card.Bottom - card.Height * 0.14f),
                        new PointF(card.X + card.Width * 0.38f, card.Y + card.Height * 0.38f),
                        new PointF(card.X + card.Width * 0.56f, card.Y + card.Height * 0.62f),
                        new PointF(card.X + card.Width * 0.68f, card.Y + card.Height * 0.5f),
                        new PointF(card.Right - card.Width * 0.1f, card.Bottom - card.Height * 0.14f)
                    });
                }
            }
            return bmp;
        }

        static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr handle);

        public static Icon ForTray()
        {
            int size = SystemInformation.SmallIconSize.Width;
            using (var bmp = Draw(Math.Max(16, size)))
            {
                // Icon.FromHandle does not own the handle: copy it, then free the original.
                IntPtr handle = bmp.GetHicon();
                try { using (var temp = Icon.FromHandle(handle)) return (Icon)temp.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        // ICO with PNG-compressed frames (supported by Windows Vista and later).
        public static byte[] CreateIco()
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
            var frames = new List<byte[]>();
            foreach (int size in sizes)
                using (var bmp = Draw(size))
                using (var ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    frames.Add(ms.ToArray());
                }

            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((short)0);
                w.Write((short)1);
                w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte dim = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                    w.Write(dim);
                    w.Write(dim);
                    w.Write((byte)0);
                    w.Write((byte)0);
                    w.Write((short)1);
                    w.Write((short)32);
                    w.Write(frames[i].Length);
                    w.Write(offset);
                    offset += frames[i].Length;
                }
                foreach (var frame in frames) w.Write(frame);
                w.Flush();
                return ms.ToArray();
            }
        }
    }
}
