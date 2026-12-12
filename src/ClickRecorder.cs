using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace ScreenshotDashboard
{
    // Records a click sequence for step-by-step guides: every click produces a screenshot of the window
    // with a marker and a step number, plus a generated description of what was clicked.
    sealed class ClickRecorder
    {
        delegate IntPtr LowLevelMouseProc(int code, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        struct MSLLHOOKSTRUCT
        {
            public CaptureNative.POINT pt;
            public uint mouseData, flags, time;
            public IntPtr extraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, LowLevelMouseProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(CaptureNative.POINT point);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);

        const int WH_MOUSE_LL = 14, WM_LBUTTONDOWN = 0x201, WM_RBUTTONDOWN = 0x204;
        const int MaxSteps = 200;
        static readonly Color Marker = ColorTranslator.FromHtml("#E24B4A");

        sealed class Click
        {
            public Point Point;
            public bool Right;
            public DateTime Time;
            public Rectangle Screen;
            public Bitmap Shot;
        }

        sealed class Step
        {
            public string Id, Path, Text;
            public Point Point;
            public bool Right;
            public DateTime Time;
        }

        readonly App app;
        readonly LowLevelMouseProc proc;
        readonly BlockingCollection<Click> queue = new BlockingCollection<Click>();
        readonly List<Step> steps = new List<Step>();
        readonly string folder, tag;
        RecorderBar bar;
        IntPtr hook;
        Thread worker;
        volatile bool paused;

        public bool Running { get { return hook != IntPtr.Zero; } }
        public string Tag { get { return tag; } }

        public ClickRecorder(App app)
        {
            this.app = app;
            proc = HookProc;
            string captureFolder;
            lock (app.Settings) captureFolder = app.Settings.CaptureFolder;
            var now = DateTime.Now;
            folder = Path.Combine(captureFolder, "Klickfolgen", "Klickfolge " + now.ToString("yyyy-MM-dd HH_mm_ss"));
            tag = "Klickfolge " + now.ToString("dd.MM.yyyy HH:mm");
        }

        // Runs on the UI thread: the low-level hook is delivered through its message loop.
        public void Start()
        {
            Directory.CreateDirectory(folder);
            app.EnsureFolderSource(folder);
            bar = new RecorderBar(this);
            bar.Show();
            hook = SetWindowsHookEx(WH_MOUSE_LL, proc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero)
            {
                bar.Close();
                throw new InvalidOperationException(L.T("Die Klick-Aufzeichnung konnte nicht gestartet werden (Fehler ") + Marshal.GetLastWin32Error() + ").");
            }
            worker = new Thread(ProcessQueue) { IsBackground = true, Name = "Click recorder" };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }

        public bool Paused
        {
            get { return paused; }
            set { paused = value; }
        }

        public int Count { get { lock (steps) return steps.Count; } }

        IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam)
        {
            int msg = wParam.ToInt32();
            if (code >= 0 && !paused && (msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN))
            {
                try
                {
                    var info = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                    var point = new Point(info.pt.X, info.pt.Y);
                    if (bar != null && !bar.IsDisposed && !bar.Bounds.Contains(point) && Count < MaxSteps)
                    {
                        // Grab the screen now, before the click changes it; the rest happens on the worker.
                        var screen = Screen.FromPoint(point).Bounds;
                        queue.Add(new Click { Point = point, Right = msg == WM_RBUTTONDOWN, Time = DateTime.Now, Screen = screen, Shot = ScreenGrab.Capture(screen) });
                    }
                }
                catch (Exception ex) { Errors.Log(ex, "Click hook"); }
            }
            return CallNextHookEx(hook, code, wParam, lParam);
        }

        void ProcessQueue()
        {
            foreach (var click in queue.GetConsumingEnumerable())
            {
                try { Process(click); }
                catch (Exception ex) { Errors.Log(ex, "Recording click"); }
                finally { click.Shot.Dispose(); }
            }
        }

        void Process(Click click)
        {
            Step last;
            lock (steps) last = steps.Count > 0 ? steps[steps.Count - 1] : null;

            // Second click of a double click: describe the previous step as double click instead.
            if (last != null && !click.Right && !last.Right && (click.Time - last.Time).TotalMilliseconds < 450 &&
                Math.Abs(click.Point.X - last.Point.X) < 6 && Math.Abs(click.Point.Y - last.Point.Y) < 6)
            {
                last.Text = last.Text.StartsWith("Click ")
                    ? "Double-click " + last.Text.Substring(6)
                    : last.Text.Replace("Klicken Sie auf", "Doppelklicken Sie auf").Replace("Klicken Sie in", "Doppelklicken Sie in");
                app.Notes.Set(last.Id, last.Text);
                return;
            }

            string element = "", kind = "";
            var lookup = Task.Run(() =>
            {
                var el = AutomationElement.FromPoint(new System.Windows.Point(click.Point.X, click.Point.Y));
                element = (el.Current.Name ?? "").Trim();
                kind = (el.Current.LocalizedControlType ?? "").Trim();
            });
            try { lookup.Wait(1500); } catch { }

            IntPtr hwnd = WindowFromPoint(new CaptureNative.POINT(click.Point.X, click.Point.Y));
            var target = WindowDescription.Of(hwnd);
            IntPtr root = CaptureNative.GetAncestor(hwnd, CaptureNative.GA_ROOT);
            var bounds = root != IntPtr.Zero ? CaptureNative.FrameBounds(root) : Rectangle.Empty;
            bounds.Intersect(click.Screen);
            if (bounds.Width < 120 || bounds.Height < 80) bounds = click.Screen;

            var area = new Rectangle(bounds.X - click.Screen.X, bounds.Y - click.Screen.Y, bounds.Width, bounds.Height);
            int n;
            lock (steps) n = steps.Count + 1;
            string text = Describe(click.Right, element, kind, target.App);

            using (var raw = ScreenGrab.Crop(click.Shot, area))
            {
                var local = new Point(click.Point.X - bounds.X, click.Point.Y - bounds.Y);
                string title = string.IsNullOrEmpty(target.Title) ? target.App : target.Title;
                string path = Path.Combine(folder, FileName(click.Time, n, title));
                string id = Library.IdForPath(path);

                Directory.CreateDirectory(EditStore.OriginalsDir);
                raw.Save(Path.Combine(EditStore.OriginalsDir, id + ".png"), ImageFormat.Png);
                string doc;
                using (var marked = DrawMarker(raw, local, n, out doc)) marked.Save(path, ImageFormat.Png);
                app.Edits.SaveDoc(id, doc);

                app.CaptureLog.Add(path, new Dictionary<string, object>
                {
                    { "mode", "Klickfolge" }, { "window title", target.Title }, { "app", target.App },
                    { "process", target.Process }, { "captured", click.Time.ToString("o") }
                });
                app.Notes.Set(id, text);
                app.Notes.AddTag(new[] { id }, tag);

                lock (steps) steps.Add(new Step { Id = id, Path = path, Text = text, Point = click.Point, Right = click.Right, Time = click.Time });
            }
            app.Library.RequestScan(800);
            if (bar != null && !bar.IsDisposed) bar.BeginInvoke(new Action(() => bar.UpdateCount(Count)));
        }

        static string Describe(bool right, string element, string kind, string appName)
        {
            string where = string.IsNullOrEmpty(appName) ? "" : " in " + appName;
            if (element.Length > 60) element = element.Substring(0, 60) + "…";
            if (L.English)
            {
                string click = right ? "Right-click" : "Click";
                if (element.Length == 0) return click + " the marked spot" + where + ".";
                return click + " “" + element + "”" + (kind.Length > 0 ? " (" + kind + ")" : "") + where + ".";
            }
            string verb = right ? "Klicken Sie mit der rechten Maustaste" : "Klicken Sie";
            if (element.Length == 0) return (right ? "Rechtsklick" : "Klicken Sie") + where + " auf die markierte Stelle.";
            string typeInfo = kind.Length > 0 ? " (" + kind + ")" : "";
            return verb + " auf „" + element + "“" + typeInfo + where + ".";
        }

        static string FileName(DateTime time, int n, string title)
        {
            var invalid = new HashSet<char>(Path.GetInvalidFileNameChars());
            var sb = new StringBuilder();
            foreach (char c in title ?? "") sb.Append(invalid.Contains(c) || char.IsControl(c) ? '_' : c);
            string clean = sb.ToString().Trim(' ', '.');
            if (clean.Length > 60) clean = clean.Substring(0, 60).TrimEnd(' ', '.');
            return time.ToString("yyyy-MM-dd HH_mm_ss") + "-Schritt " + n.ToString("00") + (clean.Length > 0 ? " - " + clean : "") + ".png";
        }

        // Same objects the editor uses (ellipse + step), so the marker stays editable.
        static Bitmap DrawMarker(Bitmap raw, Point p, int n, out string doc)
        {
            int unit = Math.Max(1, (int)Math.Round(Math.Min(raw.Width, raw.Height) / 900.0));
            int radius = 26 * unit, lw = 4 * unit, stepR = 16 * unit;
            int sx = p.X + (int)(radius * 0.8), sy = p.Y - (int)(radius * 0.8);
            sx = Math.Min(Math.Max(sx, stepR + 2), raw.Width - stepR - 2);
            sy = Math.Min(Math.Max(sy, stepR + 2), raw.Height - stepR - 2);

            var bmp = new Bitmap(raw.Width, raw.Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.DrawImage(raw, 0, 0, raw.Width, raw.Height);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var shadow = new Pen(Color.FromArgb(70, 0, 0, 0), lw))
                    g.DrawEllipse(shadow, p.X - radius, p.Y - radius + 2 * unit, radius * 2, radius * 2);
                using (var pen = new Pen(Marker, lw))
                    g.DrawEllipse(pen, p.X - radius, p.Y - radius, radius * 2, radius * 2);
                using (var fill = new SolidBrush(Marker))
                    g.FillEllipse(fill, sx - stepR, sy - stepR, stepR * 2, stepR * 2);
                using (var white = new Pen(Color.White, Math.Max(1.5f, stepR * 0.14f)))
                    g.DrawEllipse(white, sx - stepR, sy - stepR, stepR * 2, stepR * 2);
                using (var font = new Font("Segoe UI", stepR * 1.05f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.DrawString(n.ToString(), font, Brushes.White, new RectangleF(sx - stepR, sy - stepR + unit, stepR * 2, stepR * 2), format);
                }
            }

            doc = Json.Serialize(new Dictionary<string, object>
            {
                { "version", 1 }, { "crop", null },
                { "objects", new object[]
                    {
                        new Dictionary<string, object>
                        {
                            { "id", "m" + n }, { "type", "ellipse" }, { "x", p.X - radius }, { "y", p.Y - radius },
                            { "w", radius * 2 }, { "h", radius * 2 }, { "color", "#E24B4A" }, { "lw", lw }, { "fill", false }, { "shadow", true }
                        },
                        new Dictionary<string, object>
                        {
                            { "id", "s" + n }, { "type", "step" }, { "x", sx }, { "y", sy }, { "n", n },
                            { "color", "#E24B4A" }, { "r", stepR }, { "shadow", true }
                        }
                    }
                }
            });
            return bmp;
        }

        // Finish: stop recording, wait for pending clicks, hand the steps to the guide dialog.
        public void Finish()
        {
            Stop();
            int count = Count;
            if (count == 0)
            {
                TryDeleteFolder();
                app.Notify(L.T("Keine Klicks aufgezeichnet."), false);
                return;
            }
            app.Notify(count + (count == 1 ? L.T(" Schritt") : L.T(" Schritte")) + L.T(" aufgezeichnet. Die Anleitung wird vorbereitet."), false);
            app.ShowWindow("guide:" + count + ":" + tag);
        }

        public void Cancel()
        {
            Stop();
            List<Step> recorded;
            lock (steps) recorded = new List<Step>(steps);
            foreach (var s in recorded)
            {
                app.Notes.Set(s.Id, "");
                app.Notes.SetTags(s.Id, new string[0]);
                try { app.Edits.Forget(s.Id); } catch { }
            }
            TryDeleteFolder();
            app.Library.RequestScan(300);
        }

        void Stop()
        {
            if (hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(hook);
                hook = IntPtr.Zero;
            }
            queue.CompleteAdding();
            if (worker != null) worker.Join(10000);
            if (bar != null && !bar.IsDisposed) bar.Close();
            app.ClickRecordingEnded(this);
        }

        void TryDeleteFolder()
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (Exception ex) { Errors.Log(ex, "Deleting click recording"); }
        }
    }

    // Small bar at the top while recording. Excluded from screen captures so it never appears in a step.
    sealed class RecorderBar : FloatingForm
    {
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);
        const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

        readonly ClickRecorder recorder;
        readonly Label status;
        readonly Button pause;

        public RecorderBar(ClickRecorder recorder)
        {
            this.recorder = recorder;
            Size = new Size(470, 44);
            var dot = new Label { Text = "●", ForeColor = Color.FromArgb(239, 68, 68), Font = new Font("Segoe UI", 12f), Location = new Point(10, 9), Size = new Size(22, 26) };
            status = new Label { Text = L.T("Klickfolge: 0 Schritte"), ForeColor = Theme.Text, Location = new Point(32, 0), Size = new Size(170, 44), TextAlign = ContentAlignment.MiddleLeft };
            pause = MakeButton("Pause", 206, Theme.Surface);
            var finish = MakeButton(L.T("Fertig"), 290, Theme.Accent);
            var cancel = MakeButton(L.T("Abbrechen"), 374, Theme.Surface);
            pause.Click += delegate
            {
                recorder.Paused = !recorder.Paused;
                pause.Text = recorder.Paused ? L.T("Weiter") : "Pause";
                UpdateCount(recorder.Count);
            };
            finish.Click += delegate { recorder.Finish(); };
            cancel.Click += delegate
            {
                // Clicks in the confirmation box must not become steps.
                bool wasPaused = recorder.Paused;
                recorder.Paused = true;
                if (recorder.Count == 0 || MessageBox.Show(L.T("Aufzeichnung verwerfen? ") + recorder.Count + L.T(" Schritte werden gelöscht."),
                        App.WindowTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    recorder.Cancel();
                else recorder.Paused = wasPaused;
            };
            Controls.AddRange(new Control[] { dot, status, pause, finish, cancel });
            FitToScaling();
            var area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.X + (area.Width - Width) / 2, area.Y + 8);
        }

        Button MakeButton(string text, int x, Color back)
        {
            var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = Color.White, Location = new Point(x, 7), Size = new Size(80, 30), Cursor = Cursors.Hand, TabStop = false };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!Paths.Separate) try { SetWindowDisplayAffinity(Handle, WDA_EXCLUDEFROMCAPTURE); } catch { } // visible in the documentation pictures
        }

        public void UpdateCount(int count)
        {
            status.Text = (recorder.Paused ? L.T("Pausiert: ") : L.T("Klickfolge: ")) + count + (count == 1 ? L.T(" Schritt") : L.T(" Schritte"));
        }
    }
}
