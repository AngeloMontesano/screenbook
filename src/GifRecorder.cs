using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ScreenshotDashboard
{
    // Records a screen area as an animated GIF: one thread grabs frames (with the mouse pointer and a click
    // marker), another encodes them right away, so memory stays small even for long recordings.
    sealed class GifRecorder
    {
        public const int Fps = 10;
        public const int MaxSeconds = 120;

        readonly Rectangle area;
        readonly string tempPath = Path.Combine(Path.GetTempPath(), "sd-gif-" + Guid.NewGuid().ToString("N") + ".gif");
        readonly BlockingCollection<Frame> queue = new BlockingCollection<Frame>(12);
        readonly Stopwatch clock = new Stopwatch();
        Thread captureThread, encodeThread;
        GifBar bar;
        AreaFrame frame;
        volatile bool stopping, cancelled;
        long pausedTotal;
        int frames;

        public bool Paused { get; set; }
        public Rectangle Area { get { return area; } }
        public long ElapsedMs { get { return Math.Max(0, clock.ElapsedMilliseconds - pausedTotal); } }

        // Runs on the UI thread with the finished file, or null when the recording was cancelled or empty.
        public event Action<string, double> Completed;

        sealed class Frame
        {
            public int[] Pixels;
            public long Ms;
        }

        public GifRecorder(Rectangle area)
        {
            // Odd sizes are fine for GIF; just keep it inside the virtual screen.
            area.Intersect(ScreenGrab.VirtualScreen);
            this.area = area;
        }

        public void Start()
        {
            frame = new AreaFrame(area);
            frame.Show();
            bar = new GifBar(this);
            bar.Show();
            captureThread = new Thread(CaptureLoop) { IsBackground = true, Name = "GIF capture" };
            encodeThread = new Thread(EncodeLoop) { IsBackground = true, Name = "GIF encoder" };
            encodeThread.Start();
            captureThread.Start();
        }

        public void Stop(bool keep)
        {
            if (stopping) return;
            if (!keep) cancelled = true;
            stopping = true;
        }

        // Called from the capture thread when it ends (button, Esc or time limit).
        void Ended()
        {
            queue.CompleteAdding();
            encodeThread.Join();
            string result = null;
            double seconds = ElapsedMs / 1000.0;
            if (!cancelled && frames > 0) result = tempPath;
            else try { File.Delete(tempPath); } catch { }
            var ui = bar;
            if (ui != null && !ui.IsDisposed)
            {
                try
                {
                    ui.BeginInvoke(new Action(() =>
                    {
                        if (frame != null && !frame.IsDisposed) frame.Close();
                        ui.Close();
                        var done = Completed;
                        if (done != null) done(result, seconds);
                    }));
                }
                catch (InvalidOperationException) { }
            }
        }

        void CaptureLoop()
        {
            try
            {
                clock.Start();
                long next = 0, pauseStart = -1;
                while (!stopping)
                {
                    if ((CaptureNative.GetAsyncKeyState(0x1B) & 0x8000) != 0)
                    {
                        cancelled = true;
                        break;
                    }
                    if (Paused)
                    {
                        if (pauseStart < 0) pauseStart = clock.ElapsedMilliseconds;
                        Thread.Sleep(50);
                        continue;
                    }
                    if (pauseStart >= 0)
                    {
                        pausedTotal += clock.ElapsedMilliseconds - pauseStart;
                        pauseStart = -1;
                        next = ElapsedMs;
                    }
                    long now = ElapsedMs;
                    if (now >= MaxSeconds * 1000L) break;

                    try
                    {
                        using (var bmp = ScreenGrab.Capture(area))
                        {
                            DrawPointer(bmp);
                            var f = new Frame { Pixels = PixelsOf(bmp), Ms = now };
                            // If the encoder falls behind, drop the frame; the previous one simply stays longer.
                            queue.TryAdd(f, 0);
                        }
                    }
                    catch (ExternalException)
                    {
                        // Secure desktop (UAC prompt, Ctrl+Alt+Del) blocks screen reads for a moment:
                        // skip the frame instead of throwing the whole recording away.
                    }

                    next += 1000 / Fps;
                    long wait = next - ElapsedMs;
                    if (wait > 0) Thread.Sleep((int)wait);
                    else next = ElapsedMs;
                }
            }
            catch (Exception ex)
            {
                Errors.Log(ex, "GIF capture");
                cancelled = true;
            }
            finally
            {
                stopping = true;
                Ended();
            }
        }

        void EncodeLoop()
        {
            try
            {
                using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write))
                {
                    var gif = new GifWriter(fs, area.Width, area.Height);
                    int[] previous = null;
                    Frame pending = null;
                    foreach (var f in queue.GetConsumingEnumerable())
                    {
                        if (cancelled) continue;
                        if (pending == null) { pending = f; continue; }
                        // Unchanged frames just make the pending one last longer.
                        if (SamePixels(pending.Pixels, f.Pixels)) continue;
                        gif.WriteFrame(pending.Pixels, previous, Centiseconds(f.Ms - pending.Ms));
                        frames++;
                        previous = pending.Pixels;
                        pending = f;
                    }
                    if (pending != null && !cancelled)
                    {
                        gif.WriteFrame(pending.Pixels, previous, Math.Max(Centiseconds(ElapsedMs - pending.Ms), 100));
                        frames++;
                    }
                    gif.Finish();
                }
            }
            catch (Exception ex)
            {
                Errors.Log(ex, "GIF encoding");
                cancelled = true;
                // Keep draining so the capture thread never blocks.
                foreach (var _ in queue.GetConsumingEnumerable()) { }
            }
        }

        static int Centiseconds(long ms) { return (int)Math.Max(2, Math.Min(65535, Math.Round(ms / 10.0))); }

        static bool SamePixels(int[] a, int[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static int[] PixelsOf(Bitmap bmp)
        {
            var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                var px = new int[bmp.Width * bmp.Height];
                if (data.Stride == bmp.Width * 4) Marshal.Copy(data.Scan0, px, 0, px.Length);
                else for (int y = 0; y < bmp.Height; y++) Marshal.Copy(data.Scan0 + y * data.Stride, px, y * bmp.Width, bmp.Width);
                for (int i = 0; i < px.Length; i++) px[i] &= 0xFFFFFF;
                return px;
            }
            finally { bmp.UnlockBits(data); }
        }

        // --- Mouse pointer --------------------------------------------------------

        [StructLayout(LayoutKind.Sequential)]
        struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public CaptureNative.POINT pt; }

        [StructLayout(LayoutKind.Sequential)]
        struct ICONINFO { public bool fIcon; public int xHotspot; public int yHotspot; public IntPtr hbmMask; public IntPtr hbmColor; }

        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO info);
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO info);
        [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr hIcon, int w, int h, int step, IntPtr brush, int flags);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);

        void DrawPointer(Bitmap bmp)
        {
            var info = new CURSORINFO { cbSize = Marshal.SizeOf(typeof(CURSORINFO)) };
            if (!GetCursorInfo(ref info) || (info.flags & 1) == 0) return;
            int x = info.pt.X - area.X, y = info.pt.Y - area.Y;
            if (x < -40 || y < -40 || x > area.Width + 40 || y > area.Height + 40) return;

            using (var g = Graphics.FromImage(bmp))
            {
                bool down = (CaptureNative.GetAsyncKeyState(0x01) & 0x8000) != 0 || (CaptureNative.GetAsyncKeyState(0x02) & 0x8000) != 0;
                if (down)
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var fill = new SolidBrush(Color.FromArgb(110, 255, 214, 0)))
                    using (var pen = new Pen(Color.FromArgb(220, 255, 170, 0), 2f))
                    {
                        g.FillEllipse(fill, x - 16, y - 16, 32, 32);
                        g.DrawEllipse(pen, x - 16, y - 16, 32, 32);
                    }
                }
                ICONINFO icon;
                int hx = 0, hy = 0;
                if (GetIconInfo(info.hCursor, out icon))
                {
                    hx = icon.xHotspot;
                    hy = icon.yHotspot;
                    if (icon.hbmMask != IntPtr.Zero) DeleteObject(icon.hbmMask);
                    if (icon.hbmColor != IntPtr.Zero) DeleteObject(icon.hbmColor);
                }
                IntPtr hdc = g.GetHdc();
                try { DrawIconEx(hdc, x - hx, y - hy, info.hCursor, 0, 0, 0, IntPtr.Zero, 3); }
                finally { g.ReleaseHdc(hdc); }
            }
        }
    }

    // Minimal GIF89a writer: per frame only the changed rectangle, unchanged pixels transparent,
    // a local palette of the most frequent colours (15-bit histogram) and LZW compression.
    sealed class GifWriter
    {
        readonly Stream s;
        readonly int width, height;

        public GifWriter(Stream stream, int width, int height)
        {
            s = stream;
            this.width = width;
            this.height = height;
            WriteAscii("GIF89a");
            WriteShort(width);
            WriteShort(height);
            s.WriteByte(0x70); // no global colour table, 8-bit colour resolution
            s.WriteByte(0);
            s.WriteByte(0);
            // Loop forever (NETSCAPE2.0 application extension).
            s.Write(new byte[] { 0x21, 0xFF, 0x0B }, 0, 3);
            WriteAscii("NETSCAPE2.0");
            s.Write(new byte[] { 0x03, 0x01, 0x00, 0x00, 0x00 }, 0, 5);
        }

        public void Finish() { s.WriteByte(0x3B); }

        public void WriteFrame(int[] cur, int[] prev, int delayCs)
        {
            int x0 = 0, y0 = 0, x1 = width - 1, y1 = height - 1;
            if (prev != null && !ChangedBounds(cur, prev, out x0, out y0, out x1, out y1))
            {
                x0 = y0 = x1 = y1 = 0;
            }
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            bool transparent = prev != null;

            // Histogram of the changed pixels on a 5-5-5 grid, with the real average colour per cell.
            var count = new int[32768];
            var sumR = new long[32768]; var sumG = new long[32768]; var sumB = new long[32768];
            for (int y = y0; y <= y1; y++)
            {
                int row = y * width;
                for (int x = x0; x <= x1; x++)
                {
                    int c = cur[row + x];
                    if (transparent && c == prev[row + x]) continue;
                    int bin = Bin(c);
                    count[bin]++;
                    sumR[bin] += (c >> 16) & 255; sumG[bin] += (c >> 8) & 255; sumB[bin] += c & 255;
                }
            }
            var used = new List<int>();
            for (int i = 0; i < 32768; i++) if (count[i] > 0) used.Add(i);
            used.Sort((a, b) => count[b].CompareTo(count[a]));
            int maxColors = transparent ? 255 : 256;
            int n = Math.Max(1, Math.Min(maxColors, used.Count));
            var pr = new int[n]; var pg = new int[n]; var pb = new int[n];
            var map = new short[32768];
            for (int i = 0; i < n && i < used.Count; i++)
            {
                int bin = used[i];
                pr[i] = (int)(sumR[bin] / count[bin]); pg[i] = (int)(sumG[bin] / count[bin]); pb[i] = (int)(sumB[bin] / count[bin]);
                map[bin] = (short)i;
            }
            for (int i = n; i < used.Count; i++)
            {
                int bin = used[i];
                int r = (int)(sumR[bin] / count[bin]), g = (int)(sumG[bin] / count[bin]), b = (int)(sumB[bin] / count[bin]);
                int best = 0, bestD = int.MaxValue;
                for (int k = 0; k < n; k++)
                {
                    int dr = r - pr[k], dg = g - pg[k], db = b - pb[k];
                    int d = dr * dr * 3 + dg * dg * 4 + db * db * 2;
                    if (d < bestD) { bestD = d; best = k; }
                }
                map[bin] = (short)best;
            }
            int transIndex = transparent ? n : 0;

            var indices = new byte[w * h];
            for (int y = 0; y < h; y++)
            {
                int row = (y + y0) * width;
                for (int x = 0; x < w; x++)
                {
                    int c = cur[row + x + x0];
                    indices[y * w + x] = transparent && c == prev[row + x + x0] ? (byte)transIndex : (byte)map[Bin(c)];
                }
            }

            // Graphic control extension: keep the previous frame underneath (disposal 1).
            s.Write(new byte[] { 0x21, 0xF9, 0x04, (byte)((1 << 2) | (transparent ? 1 : 0)) }, 0, 4);
            WriteShort(delayCs);
            s.WriteByte((byte)transIndex);
            s.WriteByte(0);

            s.WriteByte(0x2C);
            WriteShort(x0); WriteShort(y0); WriteShort(w); WriteShort(h);
            s.WriteByte(0x87); // local colour table, 256 entries
            var table = new byte[768];
            for (int i = 0; i < n; i++) { table[i * 3] = (byte)pr[i]; table[i * 3 + 1] = (byte)pg[i]; table[i * 3 + 2] = (byte)pb[i]; }
            s.Write(table, 0, table.Length);
            Lzw(indices);
        }

        static int Bin(int c) { return (((c >> 19) & 31) << 10) | (((c >> 11) & 31) << 5) | ((c >> 3) & 31); }

        bool ChangedBounds(int[] cur, int[] prev, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = width; y0 = height; x1 = -1; y1 = -1;
            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                for (int x = 0; x < width; x++)
                {
                    if (cur[row + x] == prev[row + x]) continue;
                    if (x < x0) x0 = x;
                    if (x > x1) x1 = x;
                    if (y < y0) y0 = y;
                    y1 = y;
                }
            }
            return x1 >= 0;
        }

        void Lzw(byte[] data)
        {
            const int minCodeSize = 8, clear = 256, end = 257;
            s.WriteByte(minCodeSize);
            var bits = new BitPacker(s);
            var dict = new Dictionary<int, int>();
            int codeSize = 9, next = 258;
            bits.Write(clear, codeSize);
            int prefix = data[0];
            for (int i = 1; i < data.Length; i++)
            {
                int k = data[i];
                int key = (prefix << 8) | k, code;
                if (dict.TryGetValue(key, out code)) { prefix = code; continue; }
                bits.Write(prefix, codeSize);
                if (next < 4096)
                {
                    dict[key] = next++;
                    if (next > (1 << codeSize) && codeSize < 12) codeSize++;
                }
                else
                {
                    bits.Write(clear, codeSize);
                    dict.Clear();
                    next = 258;
                    codeSize = 9;
                }
                prefix = k;
            }
            bits.Write(prefix, codeSize);
            bits.Write(end, codeSize);
            bits.Flush();
            s.WriteByte(0);
        }

        sealed class BitPacker
        {
            readonly Stream s;
            readonly byte[] block = new byte[255];
            int used, acc, accBits;

            public BitPacker(Stream s) { this.s = s; }

            public void Write(int code, int size)
            {
                acc |= code << accBits;
                accBits += size;
                while (accBits >= 8)
                {
                    Put((byte)(acc & 255));
                    acc >>= 8;
                    accBits -= 8;
                }
            }

            void Put(byte b)
            {
                block[used++] = b;
                if (used == 255) Emit();
            }

            void Emit()
            {
                if (used == 0) return;
                s.WriteByte((byte)used);
                s.Write(block, 0, used);
                used = 0;
            }

            public void Flush()
            {
                if (accBits > 0) Put((byte)(acc & 255));
                acc = accBits = 0;
                Emit();
            }
        }

        void WriteShort(int v) { s.WriteByte((byte)(v & 255)); s.WriteByte((byte)((v >> 8) & 255)); }

        void WriteAscii(string text) { foreach (char c in text) s.WriteByte((byte)c); }
    }

    // Red outline just outside the recorded area; the inside stays click-through.
    sealed class AreaFrame : FloatingForm
    {
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);

        public AreaFrame(Rectangle area)
        {
            const int t = 3;
            var outer = Rectangle.Inflate(area, t, t);
            Bounds = outer;
            BackColor = Color.FromArgb(239, 68, 68);
            var region = new Region(new Rectangle(0, 0, outer.Width, outer.Height));
            region.Exclude(new Rectangle(t, t, area.Width, area.Height));
            Region = region;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!Paths.Separate) try { SetWindowDisplayAffinity(Handle, 0x11); } catch { } // visible in the documentation pictures
        }
    }

    // Control bar shown next to the recorded area: time, pause, done, cancel.
    sealed class GifBar : FloatingForm
    {
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);

        readonly GifRecorder recorder;
        readonly Label status;
        readonly System.Windows.Forms.Timer timer;

        public GifBar(GifRecorder recorder)
        {
            this.recorder = recorder;
            Size = new Size(400, 44);
            var dot = new Label { Text = "●", ForeColor = Color.FromArgb(239, 68, 68), Font = new Font("Segoe UI", 12f), Location = new Point(10, 9), Size = new Size(22, 26) };
            status = new Label { Text = "GIF 0:00", ForeColor = Theme.Text, Location = new Point(32, 0), Size = new Size(110, 44), TextAlign = ContentAlignment.MiddleLeft };
            var pause = MakeButton("Pause", 146, Theme.Surface);
            var finish = MakeButton(L.T("Fertig"), 230, Theme.Accent);
            var cancel = MakeButton(L.T("Abbrechen"), 314, Theme.Surface);
            pause.Click += delegate
            {
                recorder.Paused = !recorder.Paused;
                pause.Text = recorder.Paused ? L.T("Weiter") : "Pause";
                Tick();
            };
            finish.Click += delegate { recorder.Stop(true); };
            cancel.Click += delegate { recorder.Stop(false); };
            Controls.AddRange(new Control[] { dot, status, pause, finish, cancel });

            FitToScaling();
            // Above the area if there is room, else below, else inside the top edge.
            var a = recorder.Area;
            var screen = Screen.FromRectangle(a).WorkingArea;
            int x = Math.Max(screen.X, Math.Min(screen.Right - Width, a.X + (a.Width - Width) / 2));
            // For the documentation pictures the bar stays visible to captures, so it keeps more distance:
            // its shadow would otherwise show at the top of the recorded film.
            int gap = Paths.Separate ? (int)(64 * Theme.Scale) : 10;
            int y = a.Y - Height - gap;
            if (y < screen.Y) y = a.Bottom + 10;
            if (y + Height > screen.Bottom) y = Math.Max(screen.Y, a.Y + 10);
            Location = new Point(x, y);

            timer = new System.Windows.Forms.Timer { Interval = 250 };
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        void Tick()
        {
            long s = recorder.ElapsedMs / 1000;
            string time = (s / 60) + ":" + (s % 60).ToString("00");
            status.Text = (recorder.Paused ? "Pause " : "GIF ") + time + (s >= GifRecorder.MaxSeconds - 10 ? " (max " + GifRecorder.MaxSeconds / 60 + " min)" : "");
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
            if (!Paths.Separate) try { SetWindowDisplayAffinity(Handle, 0x11); } catch { } // visible in the documentation pictures
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
