using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ScreenshotDashboard
{
    // Scrolls the content under the selected area with the mouse wheel and stitches the frames.
    // Works with any app (browsers, Office, Teams) because it only relies on wheel input and the screen.
    static class ScrollCapture
    {
        const int MaxFrames = 300;
        const int MaxHeight = 32000; // the editor (Chromium canvas) cannot open taller images

        sealed class Frame
        {
            public Bitmap Image;
            public RowInfo Rows;
            public int Shift, Bottom;   // relative to the previous frame
        }

        static bool EscapePressed()
        {
            return (CaptureNative.GetAsyncKeyState(CaptureNative.VK_ESCAPE) & 0x8000) != 0;
        }

        static void Wheel(int notches)
        {
            CaptureNative.mouse_event(CaptureNative.MOUSEEVENTF_WHEEL, 0, 0, 120 * notches, UIntPtr.Zero);
        }

        // Smooth scrolling animates for a while; a frame taken mid-animation is rendered at a fractional
        // offset and does not line up with its neighbours. Wait until two grabs in a row look the same.
        static async Task<Bitmap> CaptureSettled(Rectangle area, ScrollProgress progress)
        {
            await Task.Delay(120);
            var current = ScreenGrab.Capture(area);
            var rows = RowInfo.From(current);
            for (int i = 0; i < 25; i++)
            {
                if (progress.Cancelled || EscapePressed()) break;
                await Task.Delay(80);
                var next = ScreenGrab.Capture(area);
                var nextRows = RowInfo.From(next);
                bool settled = Stitcher.Unchanged(rows, nextRows);
                current.Dispose();
                current = next;
                rows = nextRows;
                if (settled) break;
            }
            return current;
        }

        // Returns null when the user cancels with Esc.
        public static async Task<Bitmap> Run(Rectangle area, IntPtr window)
        {
            if (window != IntPtr.Zero) CaptureNative.SetForegroundWindow(window);
            var frames = new List<Frame>();
            var cursorBefore = Cursor.Position;
            try
            {
                using (var progress = new ScrollProgress(area))
                {
                    progress.Show();
                    await Task.Delay(150);
                    CaptureNative.SetCursorPos(area.X + area.Width / 2, area.Y + area.Height / 2);
                    await Task.Delay(120);

                    // 1. Scroll up until the content stops moving, so the capture starts at the very top.
                    progress.SetStatus(L.T("Scrolle zum Anfang..."));
                    RowInfo last;
                    using (var start = ScreenGrab.Capture(area)) last = RowInfo.From(start);
                    int still = 0;
                    for (int i = 0; i < 100 && still < 2; i++)
                    {
                        if (progress.Cancelled || EscapePressed()) return null;
                        Wheel(10);
                        await Task.Delay(250);
                        RowInfo now;
                        using (var img = ScreenGrab.Capture(area)) now = RowInfo.From(img);
                        still = Stitcher.Unchanged(last, now) ? still + 1 : 0;
                        last = now;
                    }

                    // 2. Scroll down step by step until the end of the content.
                    var first = await CaptureSettled(area, progress);
                    if (progress.Cancelled || EscapePressed()) { first.Dispose(); return null; }
                    frames.Add(new Frame { Image = first, Rows = RowInfo.From(first) });

                    int notches = 2;
                    double pixelsPerNotch = 0;
                    int height = area.Height;
                    int unchanged = 0;
                    int failures = 0;

                    while (frames.Count < MaxFrames && height < MaxHeight)
                    {
                        if (progress.Cancelled || EscapePressed()) return null;
                        if (progress.FinishRequested) break;

                        Wheel(-notches);
                        var image = await CaptureSettled(area, progress);
                        if (progress.Cancelled || EscapePressed()) { image.Dispose(); return null; }

                        var rows = RowInfo.From(image);
                        var previous = frames[frames.Count - 1];
                        int top, bottom;
                        int shift = Stitcher.FindShift(previous.Rows, rows, out top, out bottom);

                        if (shift == 0)
                        {
                            // Nothing moved any more: end of the content.
                            image.Dispose();
                            if (++unchanged >= 2) break;
                            continue;
                        }
                        if (shift < 0)
                        {
                            // Usually scrolled too far for an overlap: go back a little and take smaller steps.
                            image.Dispose();
                            if (++failures > 3)
                            {
                                progress.SetStatus(L.T("Inhalt konnte nicht zugeordnet werden - Aufnahme beendet"));
                                await Task.Delay(900);
                                break;
                            }
                            Wheel(Math.Max(1, notches / 2));
                            notches = Math.Max(1, notches / 2);
                            (await CaptureSettled(area, progress)).Dispose();
                            continue;
                        }

                        unchanged = 0;
                        failures = 0;
                        frames.Add(new Frame { Image = image, Rows = rows, Shift = shift, Bottom = bottom });
                        height += shift;
                        progress.SetStatus(L.T("Scroll-Aufnahme: ") + frames.Count + L.T(" Bilder, ") + height + " px");

                        // Aim for about 40 % of the visible content per step so neighbouring frames overlap well.
                        double perNotch = shift / (double)notches;
                        pixelsPerNotch = pixelsPerNotch <= 0 ? perNotch : (pixelsPerNotch + perNotch) / 2;
                        int content = area.Height - top - bottom;
                        notches = Math.Max(1, Math.Min(10, (int)(content * 0.4 / Math.Max(1.0, pixelsPerNotch))));
                    }
                }

                return Stitcher.Compose(frames.ConvertAll(f => f.Image), frames.ConvertAll(f => f.Shift), frames.ConvertAll(f => f.Bottom));
            }
            finally
            {
                foreach (var f in frames) f.Image.Dispose();
                CaptureNative.SetCursorPos(cursorBefore.X, cursorBefore.Y);
            }
        }
    }

    sealed class RowInfo
    {
        public const int Segments = 48;

        public ulong[] Hash;    // exact fingerprint of the row
        public int[] Sig;       // brightness per horizontal segment, tolerant to anti-aliasing shifts
        public bool[] Plain;    // single-colour row: matches anything, so it does not count as evidence
        public int Tolerance;

        public int Height { get { return Hash.Length; } }

        public static RowInfo From(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            // Ignore the right edge: the scrollbar thumb moves between frames.
            int usable = Math.Max(Segments, w - Math.Min(40, w / 10));
            int segWidth = usable / Segments;
            var info = new RowInfo
            {
                Hash = new ulong[h],
                Sig = new int[h * Segments],
                Plain = new bool[h],
                // Allow an average brightness difference of about 3 levels per pixel.
                Tolerance = segWidth * Segments * 3
            };
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                var row = new int[w];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, w);
                    ulong hash = 14695981039346656037UL;
                    int firstPixel = row[0] & 0xFFFFFF;
                    bool plain = true;
                    int baseIndex = y * Segments;
                    for (int x = 0; x < segWidth * Segments; x++)
                    {
                        int px = row[x] & 0xFFFFFF;
                        if (px != firstPixel) plain = false;
                        hash = (hash ^ (uint)px) * 1099511628211UL;
                        int luma = (((px >> 16) & 0xFF) * 77 + ((px >> 8) & 0xFF) * 150 + (px & 0xFF) * 29) >> 8;
                        info.Sig[baseIndex + x / segWidth] += luma;
                    }
                    info.Hash[y] = hash;
                    info.Plain[y] = plain;
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return info;
        }

        public static bool Same(RowInfo a, int ia, RowInfo b, int ib)
        {
            if (a.Hash[ia] == b.Hash[ib]) return true;
            int diff = 0, oa = ia * Segments, ob = ib * Segments;
            for (int s = 0; s < Segments; s++)
            {
                diff += Math.Abs(a.Sig[oa + s] - b.Sig[ob + s]);
                if (diff > a.Tolerance) return false;
            }
            return true;
        }

        // Content scrolled by half a pixel lands between two rows: compare with the mix of both neighbours.
        public static bool SameBlended(RowInfo a, int ia, RowInfo b, int ib)
        {
            if (Same(a, ia, b, ib)) return true;
            int oa = ia * Segments;
            for (int n = -1; n <= 1; n += 2)
            {
                int other = ib + n;
                if (other < 0 || other >= b.Height) continue;
                int ob = ib * Segments, oo = other * Segments, diff = 0;
                bool ok = true;
                for (int s = 0; s < Segments; s++)
                {
                    diff += Math.Abs(2 * a.Sig[oa + s] - b.Sig[ob + s] - b.Sig[oo + s]) / 2;
                    if (diff > a.Tolerance) { ok = false; break; }
                }
                if (ok) return true;
            }
            return false;
        }
    }

    static class Stitcher
    {
        // Nearly identical frames (a blinking caret may differ) mean the content did not move.
        public static bool Unchanged(RowInfo a, RowInfo b)
        {
            if (a.Height != b.Height) return false;
            int differing = 0;
            for (int y = 0; y < a.Height; y++)
                if (!RowInfo.Same(a, y, b, y) && ++differing > a.Height / 100) return false;
            return true;
        }

        // Returns how many pixels the content moved up between a and b (0 = unchanged, -1 = no match).
        // top / bottom: rows that stayed in place (sticky headers, toolbars, footers).
        public static int FindShift(RowInfo a, RowInfo b, out int top, out int bottom)
        {
            int h = a.Height;
            top = 0;
            bottom = 0;
            if (b.Height != h) return -1;
            if (Unchanged(a, b)) return 0;

            while (top < h && RowInfo.Same(a, top, b, top)) top++;
            while (bottom < h - top && RowInfo.Same(a, h - 1 - bottom, b, h - 1 - bottom)) bottom++;

            // Long identical blocks are blank content, not a sticky header.
            if (top > h * 0.45) top = 0;
            if (bottom > h * 0.45) bottom = 0;

            int content = h - top - bottom;
            if (content < 40) return -1;

            int shiftFound = BestShift(a, b, top, content, false);
            return shiftFound > 0 ? shiftFound : BestShift(a, b, top, content, true);
        }

        static int BestShift(RowInfo a, RowInfo b, int top, int content, bool blended)
        {
            int minOverlap = Math.Max(20, content / 10);
            int bestShift = -1;
            double bestScore = 0;
            for (int shift = 1; shift <= content - minOverlap; shift++)
            {
                int overlap = content - shift;
                int matches = 0, evidence = 0, mismatches = 0;
                // Thin lines smear over two rows at half-pixel offsets, so allow a fair share of misses;
                // the best-scoring shift still wins.
                int allowed = overlap / 5;
                for (int k = 0; k < overlap; k++)
                {
                    int ia = top + shift + k, ib = top + k;
                    bool same = blended ? RowInfo.SameBlended(a, ia, b, ib) : RowInfo.Same(a, ia, b, ib);
                    if (same)
                    {
                        matches++;
                        if (!a.Plain[ia]) evidence++;
                    }
                    else if (++mismatches > allowed) break;
                }
                if (mismatches > allowed || evidence < 3) continue;
                double score = matches / (double)overlap + evidence / (double)(overlap * 4);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestShift = shift;
                }
            }
            return bestShift;
        }

        public static Bitmap Compose(List<Bitmap> frames, List<int> shifts, List<int> bottoms)
        {
            if (frames.Count == 0) return null;
            int w = frames[0].Width, h = frames[0].Height;
            if (frames.Count == 1) return ScreenGrab.Crop(frames[0], new Rectangle(0, 0, w, h));

            // A real sticky footer is static in every step; rows that only happened to match once are content.
            int footer = int.MaxValue;
            for (int i = 1; i < bottoms.Count; i++) footer = Math.Min(footer, bottoms[i]);

            int total = h - footer;
            for (int i = 1; i < frames.Count; i++) total += shifts[i];
            total += footer;

            var result = new Bitmap(w, total, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(result))
            {
                g.Clear(Color.White);
                int y = 0;
                int firstPart = h - footer;
                g.DrawImage(frames[0], new Rectangle(0, y, w, firstPart), new Rectangle(0, 0, w, firstPart), GraphicsUnit.Pixel);
                y += firstPart;
                for (int i = 1; i < frames.Count; i++)
                {
                    int s = shifts[i];
                    var src = new Rectangle(0, h - footer - s, w, s);
                    g.DrawImage(frames[i], new Rectangle(0, y, w, s), src, GraphicsUnit.Pixel);
                    y += s;
                }
                if (footer > 0)
                {
                    var last = frames[frames.Count - 1];
                    g.DrawImage(last, new Rectangle(0, y, w, footer), new Rectangle(0, h - footer, w, footer), GraphicsUnit.Pixel);
                }
            }
            return result;
        }
    }
}
