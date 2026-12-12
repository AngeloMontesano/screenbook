using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

namespace ScreenshotDashboard
{
    // Full-screen overlay over a frozen screenshot. Drag to select a region, or click to take the
    // highlighted window / element under the cursor.
    sealed class SelectionOverlay : Form
    {
        public enum SelectionMode { Region, Window, Scroll }

        static readonly Color Accent = Color.FromArgb(96, 165, 250);
        const int MagnifierSize = 128, MagnifierZoom = 8;

        readonly Bitmap frozen;
        readonly Bitmap dimmed;
        readonly Rectangle virt;
        readonly SelectionMode mode;
        readonly List<WindowTarget> windows;

        Point? dragStart;
        bool dragging;
        Rectangle selection;      // client coordinates
        IntPtr hoverWindow;
        Point mouse;
        Rectangle lastDirty;

        public Rectangle Result { get; private set; }     // screen coordinates
        public IntPtr ResultWindow { get; private set; }

        public SelectionOverlay(Bitmap frozen, Rectangle virt, SelectionMode mode, List<WindowTarget> windows)
        {
            this.frozen = ToPArgb(frozen);
            this.virt = virt;
            this.mode = mode;
            this.windows = windows;

            dimmed = new Bitmap(this.frozen);
            using (var g = Graphics.FromImage(dimmed))
            using (var shade = new SolidBrush(Color.FromArgb(115, 10, 12, 20)))
                g.FillRectangle(shade, 0, 0, dimmed.Width, dimmed.Height);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Bounds = virt;
            KeyPreview = true;
            Cursor = Cursors.Cross;
            Text = "Screenbook selection";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        }

        static Bitmap ToPArgb(Bitmap source)
        {
            var copy = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(copy)) g.DrawImageUnscaled(source, 0, 0);
            return copy;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                frozen.Dispose();
                dimmed.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void WndProc(ref Message m)
        {
            // Spanning monitors with different scaling must not resize the overlay.
            if (m.Msg == 0x02E0) { m.Result = IntPtr.Zero; return; }
            base.WndProc(ref m);
        }

        Timer escapeWatch;

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = virt;
            CaptureNative.ForceForeground(Handle);
            Activate();
            mouse = PointToClient(Cursor.Position);
            UpdateHover();
            Invalidate();

            // Windows may refuse keyboard focus to a window opened from a hotkey; Esc must still cancel.
            escapeWatch = new Timer { Interval = 40 };
            escapeWatch.Tick += delegate
            {
                if ((CaptureNative.GetAsyncKeyState(CaptureNative.VK_ESCAPE) & 0x8000) != 0) DialogResult = DialogResult.Cancel;
            };
            escapeWatch.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (escapeWatch != null) escapeWatch.Dispose();
            base.OnFormClosed(e);
        }

        // --- Input ------------------------------------------------------------

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                return;
            }
            if (e.KeyCode == Keys.Enter && !selection.IsEmpty) Accept();
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                if (dragging)
                {
                    dragging = false;
                    dragStart = null;
                    UpdateHover();
                    Invalidate();
                }
                else DialogResult = DialogResult.Cancel;
                return;
            }
            if (e.Button == MouseButtons.Left && mode != SelectionMode.Window) dragStart = e.Location;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            mouse = e.Location;
            if (dragStart.HasValue)
            {
                var start = dragStart.Value;
                if (!dragging && (Math.Abs(e.X - start.X) > 3 || Math.Abs(e.Y - start.Y) > 3)) dragging = true;
                if (dragging)
                    selection = Rectangle.FromLTRB(
                        Math.Min(start.X, e.X), Math.Min(start.Y, e.Y),
                        Math.Max(start.X, e.X) + 1, Math.Max(start.Y, e.Y) + 1);
            }
            else
            {
                UpdateHover();
            }
            InvalidateDirty();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (dragging)
            {
                dragging = false;
                dragStart = null;
                if (selection.Width >= 4 && selection.Height >= 4)
                {
                    hoverWindow = WindowAt(Center(selection));
                    Accept();
                }
                return;
            }
            dragStart = null;
            if (!selection.IsEmpty) Accept();
        }

        void Accept()
        {
            var screen = selection;
            screen.Offset(virt.Location);
            Result = screen;
            ResultWindow = hoverWindow;
            DialogResult = DialogResult.OK;
        }

        static Point Center(Rectangle r) { return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }

        IntPtr WindowAt(Point client)
        {
            var screen = new Point(client.X + virt.X, client.Y + virt.Y);
            var top = windows.FirstOrDefault(w => w.Bounds.Contains(screen));
            return top == null ? IntPtr.Zero : top.Handle;
        }

        void UpdateHover()
        {
            var screen = new Point(mouse.X + virt.X, mouse.Y + virt.Y);
            var top = windows.FirstOrDefault(w => w.Bounds.Contains(screen));
            if (top == null)
            {
                selection = Rectangle.Empty;
                hoverWindow = IntPtr.Zero;
                return;
            }

            Rectangle r = top.Bounds;
            if (mode != SelectionMode.Window)
            {
                IntPtr child = ScreenGrab.DeepestChild(top.Handle, screen);
                if (child != top.Handle)
                {
                    var childBounds = ScreenGrab.WindowBounds(child);
                    childBounds.Intersect(top.Bounds);
                    if (childBounds.Width >= 16 && childBounds.Height >= 16) r = childBounds;
                }
            }
            r.Offset(-virt.X, -virt.Y);
            r.Intersect(ClientRectangle);
            selection = r;
            hoverWindow = top.Handle;
        }

        // --- Painting -----------------------------------------------------------

        void InvalidateDirty()
        {
            var dirty = Rectangle.Union(Inflate(selection, 40), MagnifierBounds());
            dirty = Rectangle.Union(dirty, LabelBounds());
            var both = lastDirty.IsEmpty ? dirty : Rectangle.Union(lastDirty, dirty);
            lastDirty = dirty;
            Invalidate(both);
        }

        static Rectangle Inflate(Rectangle r, int by)
        {
            if (r.IsEmpty) return r;
            r.Inflate(by, by);
            return r;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var clip = e.ClipRectangle;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(dimmed, clip, clip, GraphicsUnit.Pixel);
            g.CompositingMode = CompositingMode.SourceOver;

            if (!selection.IsEmpty)
            {
                var visible = Rectangle.Intersect(selection, clip);
                if (!visible.IsEmpty) g.DrawImage(frozen, visible, visible, GraphicsUnit.Pixel);
                using (var pen = new Pen(Accent, 2f))
                {
                    var border = selection;
                    border.Inflate(1, 1);
                    g.DrawRectangle(pen, border.X, border.Y, border.Width - 1, border.Height - 1);
                }
                DrawLabel(g);
            }

            if (mode != SelectionMode.Window) DrawMagnifier(g);
        }

        string LabelText()
        {
            string size = selection.Width + " × " + selection.Height;
            if (mode == SelectionMode.Scroll && !dragging) return size + L.T("   Klicken startet die Scroll-Aufnahme  •  Esc bricht ab");
            if (mode == SelectionMode.Window) return size + L.T("   Klicken nimmt das Fenster auf  •  Esc bricht ab");
            return size;
        }

        Rectangle LabelBounds()
        {
            if (selection.IsEmpty) return Rectangle.Empty;
            Size text = TextRenderer.MeasureText(LabelText(), Font);
            int w = text.Width + 16, h = text.Height + 8;
            int x = selection.X;
            int y = selection.Y - h - 6;
            if (y < 0) y = selection.Y + 6;
            x = Math.Max(0, Math.Min(x, ClientSize.Width - w));
            return new Rectangle(x, y, w, h);
        }

        void DrawLabel(Graphics g)
        {
            var bounds = LabelBounds();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = RoundedRect(bounds, 6))
            using (var bg = new SolidBrush(Color.FromArgb(230, 24, 26, 34)))
                g.FillPath(bg, path);
            g.SmoothingMode = SmoothingMode.None;
            TextRenderer.DrawText(g, LabelText(), Font, bounds, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        Rectangle MagnifierBounds()
        {
            int x = mouse.X + 24, y = mouse.Y + 24;
            int h = MagnifierSize + 22;
            if (x + MagnifierSize > ClientSize.Width) x = mouse.X - 24 - MagnifierSize;
            if (y + h > ClientSize.Height) y = mouse.Y - 24 - h;
            return new Rectangle(x, y, MagnifierSize, h);
        }

        void DrawMagnifier(Graphics g)
        {
            var bounds = MagnifierBounds();
            var view = new Rectangle(bounds.X, bounds.Y, MagnifierSize, MagnifierSize);
            int span = MagnifierSize / MagnifierZoom;
            var source = new Rectangle(mouse.X - span / 2, mouse.Y - span / 2, span, span);

            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var bg = new SolidBrush(Color.Black)) g.FillRectangle(bg, view);
            g.DrawImage(frozen, view, source, GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;

            int cell = MagnifierZoom;
            int cx = view.X + (span / 2) * cell, cy = view.Y + (span / 2) * cell;
            using (var cross = new Pen(Color.FromArgb(160, Accent), 1f))
            {
                g.DrawLine(cross, view.X, cy + cell / 2, view.Right, cy + cell / 2);
                g.DrawLine(cross, cx + cell / 2, view.Y, cx + cell / 2, view.Bottom);
            }
            using (var center = new Pen(Color.White, 1f)) g.DrawRectangle(center, cx, cy, cell, cell);
            using (var border = new Pen(Color.FromArgb(200, Color.White), 1f)) g.DrawRectangle(border, view);

            var info = new Rectangle(view.X, view.Bottom, MagnifierSize, 22);
            using (var bg = new SolidBrush(Color.FromArgb(230, 24, 26, 34))) g.FillRectangle(bg, info);
            int px = mouse.X + virt.X, py = mouse.Y + virt.Y;
            TextRenderer.DrawText(g, px + ", " + py, Font, info, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
