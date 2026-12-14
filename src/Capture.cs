using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Screenbook
{
    static class CaptureNative
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
            public Rectangle ToRectangle() { return Rectangle.FromLTRB(Left, Top, Right, Bottom); }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X, Y;
            public POINT(int x, int y) { X = x; Y = y; }
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] public static extern bool ScreenToClient(IntPtr hWnd, ref POINT point);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr ChildWindowFromPointEx(IntPtr parent, POINT point, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, int data, UIntPtr extraInfo);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out RECT value, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);

        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr src, int srcX, int srcY, uint rop);

        public const uint SRCCOPY = 0x00CC0020, CAPTUREBLT = 0x40000000;
        public const uint GA_ROOT = 2;
        public const uint CWP_SKIPINVISIBLE = 1, CWP_SKIPTRANSPARENT = 4;
        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14, DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const uint MOUSEEVENTF_WHEEL = 0x0800;
        public const int VK_ESCAPE = 0x1B;

        public static string WindowText(IntPtr hWnd)
        {
            var sb = new StringBuilder(512);
            GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        // Visible bounds without the invisible resize border Windows 10/11 adds around windows.
        public static Rectangle FrameBounds(IntPtr hWnd)
        {
            RECT r;
            if (DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT))) == 0)
                return r.ToRectangle();
            return GetWindowRect(hWnd, out r) ? r.ToRectangle() : Rectangle.Empty;
        }

        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint attach, uint attachTo, bool doAttach);
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

        // Joins the input queue of the current foreground window so Windows allows taking the focus.
        public static void ForceForeground(IntPtr hWnd)
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == hWnd) return;
            uint unusedPid;
            uint foregroundThread = GetWindowThreadProcessId(foreground, out unusedPid);
            uint ownThread = GetCurrentThreadId();
            bool attached = foregroundThread != ownThread && AttachThreadInput(ownThread, foregroundThread, true);
            try
            {
                BringWindowToTop(hWnd);
                SetForegroundWindow(hWnd);
            }
            finally
            {
                if (attached) AttachThreadInput(ownThread, foregroundThread, false);
            }
        }

        public static void RoundCorners(IntPtr hWnd)
        {
            int round = 2;
            try { DwmSetWindowAttribute(hWnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int)); } catch { }
        }
    }

    public sealed class WindowTarget
    {
        public IntPtr Handle;
        public Rectangle Bounds;
    }

    static class ScreenGrab
    {
        public static Rectangle VirtualScreen { get { return SystemInformation.VirtualScreen; } }

        // BitBlt directly: Graphics.CopyFromScreen rejects SRCCOPY | CAPTUREBLT, which is needed
        // to include layered windows such as menus and tooltips.
        public static Bitmap Capture(Rectangle area)
        {
            var bmp = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppRgb);
            bool ok = false;
            try
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr target = g.GetHdc();
                    IntPtr screen = CaptureNative.GetDC(IntPtr.Zero);
                    try
                    {
                        if (!CaptureNative.BitBlt(target, 0, 0, area.Width, area.Height, screen, area.X, area.Y,
                                CaptureNative.SRCCOPY | CaptureNative.CAPTUREBLT))
                            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                    }
                    finally
                    {
                        CaptureNative.ReleaseDC(IntPtr.Zero, screen);
                        g.ReleaseHdc(target);
                    }
                }
                ok = true;
                return bmp;
            }
            finally
            {
                if (!ok) bmp.Dispose(); // a failed grab must not leak a full-screen bitmap
            }
        }

        public static Bitmap Crop(Bitmap source, Rectangle area)
        {
            area.Intersect(new Rectangle(Point.Empty, source.Size));
            if (area.Width <= 0 || area.Height <= 0) throw new ArgumentException(L.T("Leere Auswahl"));
            var result = new Bitmap(area.Width, area.Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(result))
                g.DrawImage(source, new Rectangle(Point.Empty, area.Size), area, GraphicsUnit.Pixel);
            return result;
        }

        // Top-level windows in z-order (topmost first), as candidates for window selection.
        public static List<WindowTarget> TopLevelWindows()
        {
            var list = new List<WindowTarget>();
            CaptureNative.EnumWindows((h, l) =>
            {
                if (!CaptureNative.IsWindowVisible(h) || CaptureNative.IsIconic(h)) return true;
                int cloaked;
                if (CaptureNative.DwmGetWindowAttribute(h, CaptureNative.DWMWA_CLOAKED, out cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
                int exStyle = CaptureNative.GetWindowLong(h, -20);
                if ((exStyle & 0x20) != 0) return true; // WS_EX_TRANSPARENT: click-through overlays
                var bounds = CaptureNative.FrameBounds(h);
                if (bounds.Width < 8 || bounds.Height < 8) return true;
                list.Add(new WindowTarget { Handle = h, Bounds = bounds });
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public static IntPtr DeepestChild(IntPtr top, Point screenPoint)
        {
            IntPtr current = top;
            for (int depth = 0; depth < 25; depth++)
            {
                var p = new CaptureNative.POINT(screenPoint.X, screenPoint.Y);
                CaptureNative.ScreenToClient(current, ref p);
                IntPtr child = CaptureNative.ChildWindowFromPointEx(current, p,
                    CaptureNative.CWP_SKIPINVISIBLE | CaptureNative.CWP_SKIPTRANSPARENT);
                if (child == IntPtr.Zero || child == current) break;
                current = child;
            }
            return current;
        }

        public static Rectangle WindowBounds(IntPtr hWnd)
        {
            CaptureNative.RECT r;
            return CaptureNative.GetWindowRect(hWnd, out r) ? r.ToRectangle() : Rectangle.Empty;
        }
    }

    public sealed class WindowDescription
    {
        public string Title = "", Process = "", App = "";

        public static WindowDescription Of(IntPtr hWnd)
        {
            var d = new WindowDescription();
            if (hWnd == IntPtr.Zero) return d;
            IntPtr root = CaptureNative.GetAncestor(hWnd, CaptureNative.GA_ROOT);
            if (root != IntPtr.Zero) hWnd = root;
            d.Title = CaptureNative.WindowText(hWnd).Trim();
            try
            {
                uint pid;
                CaptureNative.GetWindowThreadProcessId(hWnd, out pid);
                using (var p = System.Diagnostics.Process.GetProcessById((int)pid))
                {
                    d.Process = p.ProcessName;
                    try
                    {
                        var info = p.MainModule.FileVersionInfo;
                        d.App = Pick(info.FileDescription, info.ProductName);
                    }
                    catch { }
                }
            }
            catch { }
            if (string.IsNullOrEmpty(d.App)) d.App = d.Process;
            return d;
        }

        // FileDescription is the friendly name ("Microsoft Outlook"); some vendors put a sentence there.
        static string Pick(string description, string product)
        {
            if (!string.IsNullOrWhiteSpace(description) && description.Trim().Length <= 40) return description.Trim();
            if (!string.IsNullOrWhiteSpace(product) && product.Trim().Length <= 40) return product.Trim();
            return "";
        }
    }

    // Remembers how each saved capture was taken, keyed by file path.
    public sealed class CaptureLog
    {
        readonly object sync = new object();
        Dictionary<string, Dictionary<string, object>> entries = new Dictionary<string, Dictionary<string, object>>();

        public static string FilePath { get { return Path.Combine(Paths.Roaming, "captures.json"); } }

        public void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                LoadJson(Json.ReadShared(FilePath));
            }
            catch (Exception ex) { Errors.Log(ex, "Loading capture log"); }
        }

        public void LoadJson(string json)
        {
            var root = Json.Parse(json) as Dictionary<string, object>;
            var fresh = new Dictionary<string, Dictionary<string, object>>();
            if (root != null)
                foreach (var kv in root)
                {
                    var d = kv.Value as Dictionary<string, object>;
                    if (d != null) fresh[kv.Key.ToLowerInvariant()] = d;
                }
            lock (sync) entries = fresh;
        }

        public void Add(string path, Dictionary<string, object> info)
        {
            lock (sync)
            {
                entries[Path.GetFullPath(path).ToLowerInvariant()] = info;
                Save();
            }
        }

        // Called under the lock, so writes land in the same order as the changes.
        void Save()
        {
            try { Json.WriteAtomic(FilePath, Json.Serialize(entries)); } catch (Exception ex) { Errors.Log(ex, "Saving capture log"); }
        }

        public void Move(string oldPath, string newPath)
        {
            lock (sync)
            {
                Dictionary<string, object> d;
                string key = Path.GetFullPath(oldPath).ToLowerInvariant();
                if (!entries.TryGetValue(key, out d)) return;
                entries.Remove(key);
                entries[Path.GetFullPath(newPath).ToLowerInvariant()] = d;
                Save();
            }
        }

        public Dictionary<string, object> Get(string fullPath)
        {
            lock (sync)
            {
                Dictionary<string, object> d;
                return entries.TryGetValue(fullPath.ToLowerInvariant(), out d) ? d : null;
            }
        }
    }

    public sealed class CaptureService
    {
        readonly App app;
        bool busy;
        CapturePreview preview;

        public CaptureService(App app) { this.app = app; }

        public static readonly string[] Modes = { "region", "window", "fullscreen", "scrolling", "delayed", "text", "clicks", "gif" };

        GifRecorder gif;
        public bool GifRunning { get { return gif != null; } }

        // Runs on the UI thread.
        public async void Start(string mode, bool fromHotkey, bool fromDashboard)
        {
            if (mode == "gif")
            {
                StartGif(fromDashboard);
                return;
            }
            if (mode == "clicks")
            {
                // The recording runs in the background while the user works; get the dashboard out of the way.
                IntPtr dashboard = fromDashboard ? Native.FindAppWindow(App.WindowCaption) : IntPtr.Zero;
                if (dashboard != IntPtr.Zero) CaptureNative.ShowWindow(dashboard, 6);
                app.ToggleClickRecording();
                return;
            }
            if (busy) return;
            busy = true;
            try
            {
                if (preview != null && !preview.IsDisposed) preview.Close();
                IntPtr foreground = CaptureNative.GetForegroundWindow();

                if (fromDashboard)
                {
                    IntPtr dashboard = Native.FindAppWindow(App.WindowCaption);
                    if (dashboard != IntPtr.Zero)
                    {
                        CaptureNative.ShowWindow(dashboard, 6); // SW_MINIMIZE
                        await Task.Delay(400);
                    }
                }

                Bitmap image = null;
                IntPtr window = IntPtr.Zero;
                string savedMode = mode;

                switch (mode)
                {
                    case "region":
                        image = SelectAndCrop(SelectionOverlay.SelectionMode.Region, out window);
                        break;
                    case "window":
                        if (fromHotkey && foreground != IntPtr.Zero)
                        {
                            window = foreground;
                            image = CaptureWindow(foreground);
                        }
                        else image = SelectAndCrop(SelectionOverlay.SelectionMode.Window, out window);
                        break;
                    case "fullscreen":
                    {
                        var screen = Screen.FromPoint(Cursor.Position).Bounds;
                        window = foreground;
                        using (var full = ScreenGrab.Capture(screen))
                            image = ScreenGrab.Crop(full, new Rectangle(Point.Empty, screen.Size));
                        break;
                    }
                    case "delayed":
                    {
                        int seconds;
                        lock (app.Settings) seconds = app.Settings.CaptureDelay;
                        if (!await Countdown.Run(seconds)) break;
                        savedMode = "region";
                        image = SelectAndCrop(SelectionOverlay.SelectionMode.Region, out window);
                        break;
                    }
                    case "text":
                        image = SelectAndCrop(SelectionOverlay.SelectionMode.Region, out window);
                        break;
                    case "scrolling":
                    {
                        var selection = Select(SelectionOverlay.SelectionMode.Scroll);
                        if (selection == null) break;
                        window = selection.Item2;
                        image = await ScrollCapture.Run(selection.Item1, window);
                        break;
                    }
                    default:
                        throw new ArgumentException("Unknown capture mode: " + mode);
                }

                if (image == null)
                {
                    if (fromDashboard) app.ShowWindow(null);
                    return;
                }

                if (mode == "text")
                {
                    using (image) await CopyText(image);
                    if (fromDashboard) app.ShowWindow(null);
                    return;
                }

                using (image) Finish(image, savedMode, window, fromDashboard);
            }
            catch (Exception ex)
            {
                Errors.Log(ex, "Capture " + mode);
                app.Notify(L.T("Aufnahme fehlgeschlagen: ") + Errors.Message(ex), true);
            }
            finally
            {
                busy = false;
            }
        }

        // Second start (hotkey or tray) while recording finishes the GIF.
        async void StartGif(bool fromDashboard)
        {
            if (gif != null)
            {
                gif.Stop(true);
                return;
            }
            if (busy) return;
            busy = true;
            try
            {
                if (preview != null && !preview.IsDisposed) preview.Close();
                if (fromDashboard)
                {
                    IntPtr dashboard = Native.FindAppWindow(App.WindowCaption);
                    if (dashboard != IntPtr.Zero)
                    {
                        CaptureNative.ShowWindow(dashboard, 6);
                        await Task.Delay(400);
                    }
                }
                var selection = Select(SelectionOverlay.SelectionMode.Region);
                if (selection == null)
                {
                    if (fromDashboard) app.ShowWindow(null);
                    return;
                }
                var recorder = new GifRecorder(selection.Item1);
                if (recorder.Area.Width < 8 || recorder.Area.Height < 8) return;
                IntPtr window = selection.Item2;
                recorder.Completed += (file, seconds) =>
                {
                    gif = null;
                    FinishGif(file, seconds, window, fromDashboard);
                };
                gif = recorder;
                recorder.Start();
            }
            catch (Exception ex)
            {
                gif = null;
                Errors.Log(ex, "GIF recording");
                app.Notify(L.T("GIF-Aufnahme fehlgeschlagen: ") + Errors.Message(ex), true);
            }
            finally
            {
                busy = false;
            }
        }

        void FinishGif(string temp, double seconds, IntPtr window, bool fromDashboard)
        {
            if (temp == null)
            {
                if (fromDashboard) app.ShowWindow(null);
                return;
            }
            try
            {
                var target = WindowDescription.Of(window);
                string folder;
                bool toClipboard;
                lock (app.Settings)
                {
                    folder = app.Settings.CaptureFolder;
                    toClipboard = app.Settings.CaptureToClipboard;
                }
                Directory.CreateDirectory(folder);
                string path = UniquePath(folder, FileName(target.Title), ".gif");
                File.Move(temp, path);
                app.CaptureLog.Add(path, new Dictionary<string, object>
                {
                    { "mode", ModeLabel("gif") },
                    { "window title", target.Title },
                    { "app", target.App },
                    { "process", target.Process },
                    { "duration", Math.Round(seconds, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + " s" },
                    { "captured", DateTime.Now.ToString("o") }
                });
                app.EnsureFolderSource(folder);
                app.Library.RequestScan(200);

                // As a file, so it can be pasted straight into Teams, Outlook or Explorer.
                if (toClipboard)
                {
                    try { Clipboard.SetFileDropList(new System.Collections.Specialized.StringCollection { path }); }
                    catch (Exception ex) { Errors.Log(ex, "Clipboard"); }
                }

                double mb = new FileInfo(path).Length / 1048576.0;
                if (fromDashboard) app.ShowWindow("select:" + Library.IdForPath(path));
                else app.Notify(string.Format("GIF gespeichert ({0:0} s, {1:0.0} MB){2}.", seconds, mb,
                    toClipboard ? L.T(", als Datei in der Zwischenablage") : ""), false);
            }
            catch (Exception ex)
            {
                Errors.Log(ex, "Saving GIF");
                app.Notify(L.T("GIF konnte nicht gespeichert werden: ") + Errors.Message(ex), true);
            }
        }

        Tuple<Rectangle, IntPtr> Select(SelectionOverlay.SelectionMode mode)
        {
            var virt = ScreenGrab.VirtualScreen;
            var windows = ScreenGrab.TopLevelWindows();
            using (var frozen = ScreenGrab.Capture(virt))
            using (var overlay = new SelectionOverlay(frozen, virt, mode, windows))
            {
                if (overlay.ShowDialog() != DialogResult.OK) return null;
                return Tuple.Create(overlay.Result, overlay.ResultWindow);
            }
        }

        Bitmap SelectAndCrop(SelectionOverlay.SelectionMode mode, out IntPtr window)
        {
            window = IntPtr.Zero;
            var virt = ScreenGrab.VirtualScreen;
            var windows = ScreenGrab.TopLevelWindows();
            var frozen = ScreenGrab.Capture(virt);
            try
            {
                using (var overlay = new SelectionOverlay(frozen, virt, mode, windows))
                {
                    if (overlay.ShowDialog() != DialogResult.OK) return null;
                    window = overlay.ResultWindow;
                    var area = overlay.Result;
                    area.Offset(-virt.X, -virt.Y);
                    return ScreenGrab.Crop(frozen, area);
                }
            }
            finally
            {
                frozen.Dispose();
            }
        }

        // "Text aufnehmen": recognize the selected area and put the text on the clipboard; no file is saved.
        async Task CopyText(Bitmap image)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "sd-text-" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                // Windows OCR misses small text; enlarge thin selections such as a single line.
                double factor = image.Height < 100 ? Math.Min(3.0, 100.0 / Math.Max(1, image.Height)) : 1.0;
                if (factor > 1.01)
                {
                    using (var big = new Bitmap((int)(image.Width * factor), (int)(image.Height * factor), PixelFormat.Format24bppRgb))
                    {
                        using (var g = Graphics.FromImage(big))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.DrawImage(image, 0, 0, big.Width, big.Height);
                        }
                        big.Save(tmp, ImageFormat.Png);
                    }
                }
                else image.Save(tmp, ImageFormat.Png);

                string text = await Task.Run(() => app.Ocr.Recognize(tmp));
                if (string.IsNullOrWhiteSpace(text))
                {
                    app.Notify(L.T("Im ausgewählten Bereich wurde kein Text erkannt."), false);
                    return;
                }
                Clipboard.SetText(text);
                string preview = text.Replace("\n", "  ");
                if (preview.Length > 100) preview = preview.Substring(0, 100) + "…";
                app.Notify(L.T("Text kopiert (") + text.Length + L.T(" Zeichen): ") + preview, false);
            }
            finally
            {
                try { File.Delete(tmp); } catch { }
            }
        }

        static Bitmap CaptureWindow(IntPtr hWnd)
        {
            IntPtr root = CaptureNative.GetAncestor(hWnd, CaptureNative.GA_ROOT);
            if (root != IntPtr.Zero) hWnd = root;
            var bounds = CaptureNative.FrameBounds(hWnd);
            bounds.Intersect(ScreenGrab.VirtualScreen);
            if (bounds.Width <= 0 || bounds.Height <= 0) throw new InvalidOperationException(L.T("Das Fenster ist auf keinem Bildschirm sichtbar"));
            using (var shot = ScreenGrab.Capture(bounds))
                return ScreenGrab.Crop(shot, new Rectangle(Point.Empty, bounds.Size));
        }

        void Finish(Bitmap image, string mode, IntPtr window, bool fromDashboard)
        {
            var target = WindowDescription.Of(window);
            string folder, format;
            bool toClipboard, showPreview;
            lock (app.Settings)
            {
                folder = app.Settings.CaptureFolder;
                format = app.Settings.CaptureFormat;
                toClipboard = app.Settings.CaptureToClipboard;
                showPreview = app.Settings.CapturePreview;
            }

            Directory.CreateDirectory(folder);
            string path = UniquePath(folder, FileName(target.Title), format == "jpg" ? ".jpg" : ".png");
            if (format == "jpg") Imaging.SaveJpeg(image, path, 92);
            else image.Save(path, ImageFormat.Png);

            app.CaptureLog.Add(path, new Dictionary<string, object>
            {
                { "mode", ModeLabel(mode) },
                { "window title", target.Title },
                { "app", target.App },
                { "process", target.Process },
                { "captured", DateTime.Now.ToString("o") }
            });
            app.EnsureFolderSource(folder);
            app.Library.RequestScan(200);

            if (toClipboard)
            {
                try { ImageEffects.CopyToClipboard(image, app.CopyEffects); } catch (Exception ex) { Errors.Log(ex, "Clipboard"); }
            }

            string id = Library.IdForPath(path);
            if (fromDashboard)
            {
                app.ShowWindow("select:" + id);
            }
            else if (showPreview)
            {
                preview = new CapturePreview(app, path, id, image, target, toClipboard);
                preview.Show();
            }
        }

        public static string ModeLabel(string mode)
        {
            switch (mode)
            {
                case "region": return "Region";
                case "window": return "Window";
                case "fullscreen": return "Full screen";
                case "scrolling": return "Scrolling";
                case "gif": return "GIF";
                case "combined": return "Combined";
                default: return mode;
            }
        }

        // "yyyy-MM-dd HH_mm_ss-Title" name, so the library parses time and window title back out.
        // A PNG composed in the dashboard (several screenshots in one image) becomes a new capture.
        public string SaveComposite(byte[] png, string title, int count)
        {
            string folder, format;
            lock (app.Settings)
            {
                folder = app.Settings.CaptureFolder;
                format = app.Settings.CaptureFormat;
            }
            Directory.CreateDirectory(folder);
            string path = UniquePath(folder, FileName(string.IsNullOrWhiteSpace(title) ? "Kombiniert" : title), format == "jpg" ? ".jpg" : ".png");
            if (format == "jpg")
            {
                using (var ms = new MemoryStream(png))
                using (var img = Image.FromStream(ms))
                using (var flat = new Bitmap(img.Width, img.Height, PixelFormat.Format24bppRgb))
                {
                    using (var g = Graphics.FromImage(flat))
                    {
                        g.Clear(Color.White);
                        g.DrawImage(img, 0, 0, img.Width, img.Height);
                    }
                    Imaging.SaveJpeg(flat, path, 92);
                }
            }
            else File.WriteAllBytes(path, png);

            app.CaptureLog.Add(path, new Dictionary<string, object>
            {
                { "mode", ModeLabel("combined") },
                { "window title", string.IsNullOrWhiteSpace(title) ? "Kombiniert" : title },
                { "app", "Screenbook" },
                { "combined", count + L.T(" Bilder") },
                { "captured", DateTime.Now.ToString("o") }
            });
            app.EnsureFolderSource(folder);
            app.Library.RequestScan(0);
            return Library.IdForPath(path);
        }

        static string FileName(string title)
        {
            var invalid = new HashSet<char>(Path.GetInvalidFileNameChars());
            var sb = new StringBuilder();
            foreach (char c in title ?? "") sb.Append(invalid.Contains(c) || char.IsControl(c) ? '_' : c);
            string clean = string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).Trim(' ', '.');
            if (clean.Length > 80) clean = clean.Substring(0, 80).TrimEnd(' ', '.');
            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH_mm_ss");
            return clean.Length > 0 ? stamp + "-" + clean : stamp;
        }

        static string UniquePath(string folder, string name, string ext)
        {
            string path = Path.Combine(folder, name + ext);
            for (int i = 2; File.Exists(path); i++) path = Path.Combine(folder, name + " (" + i + ")" + ext);
            return path;
        }
    }
}
