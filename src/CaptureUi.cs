using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ScreenshotDashboard
{
    static class Theme
    {
        public static readonly Color Background = Color.FromArgb(28, 31, 38);
        public static readonly Color Surface = Color.FromArgb(40, 44, 54);
        public static readonly Color SurfaceHover = Color.FromArgb(58, 64, 78);
        public static readonly Color Text = Color.FromArgb(235, 238, 245);
        public static readonly Color Muted = Color.FromArgb(150, 158, 175);
        public static readonly Color Accent = Color.FromArgb(96, 165, 250);
        public static readonly Font Ui = new Font("Segoe UI", 9f);
        public static readonly Font UiBold = new Font("Segoe UI Semibold", 9.5f);
        public static readonly Font Icons = new Font("Segoe MDL2 Assets", 11f);
        // Display scaling of Windows, 1.5 for 150 %. Fonts follow it on their own, sizes given in pixels do not.
        public static readonly float Scale = ReadScale();

        static float ReadScale()
        {
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f); }
            catch { return 1f; }
        }
    }

    // Borderless dark tool window that never steals focus.
    class FloatingForm : Form
    {
        public FloatingForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = Theme.Ui;
            AutoScaleMode = AutoScaleMode.None;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        // The layouts are written for 100 %. Call this once everything is placed, before the window is positioned.
        protected void FitToScaling()
        {
            if (Theme.Scale > 1.01f) Scale(new SizeF(Theme.Scale, Theme.Scale));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80 | 0x08; // WS_EX_TOOLWINDOW | WS_EX_TOPMOST
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            CaptureNative.RoundCorners(Handle);
        }
    }

    sealed class FlatIconButton : Button
    {
        public FlatIconButton(string glyph, string tooltip, ToolTip tips)
        {
            Text = glyph;
            Font = Theme.Icons;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            FlatAppearance.MouseOverBackColor = Theme.SurfaceHover;
            FlatAppearance.MouseDownBackColor = Theme.Accent;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Size = new Size(48, 34);
            Cursor = Cursors.Hand;
            TabStop = false;
            tips.SetToolTip(this, tooltip);
        }
    }

    sealed class ScrollProgress : FloatingForm
    {
        readonly Label status;
        public bool FinishRequested { get; private set; }
        public bool Cancelled { get; private set; }

        public ScrollProgress(Rectangle area)
        {
            Size = new Size(548, 44);
            status = new Label
            {
                Text = L.T("Scroll-Aufnahme..."),
                ForeColor = Theme.Text,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(14, 0),
                Size = new Size(320, 44)
            };
            var finish = new Button
            {
                Text = L.T("Fertig"),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Accent,
                ForeColor = Color.White,
                Location = new Point(338, 7),
                Size = new Size(84, 30),
                Cursor = Cursors.Hand
            };
            finish.FlatAppearance.BorderSize = 0;
            finish.Click += delegate { FinishRequested = true; };
            var cancel = new Button
            {
                Text = L.T("Abbrechen (Esc)"),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Location = new Point(428, 7),
                Size = new Size(112, 30),
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8f)
            };
            cancel.FlatAppearance.BorderSize = 0;
            cancel.Click += delegate { Cancelled = true; };
            Controls.Add(status);
            Controls.Add(finish);
            Controls.Add(cancel);
            FitToScaling();
            Location = PlaceOutside(area, Size);
        }

        public void SetStatus(string text) { status.Text = text; }

        // Keep the bar out of the captured area, otherwise it ends up in the screenshot.
        static Point PlaceOutside(Rectangle area, Size size)
        {
            var screen = Screen.FromRectangle(area).Bounds;
            int x = Math.Max(screen.X + 8, Math.Min(area.X + (area.Width - size.Width) / 2, screen.Right - size.Width - 8));
            if (area.Y - size.Height - 8 >= screen.Y) return new Point(x, area.Y - size.Height - 8);
            if (area.Bottom + size.Height + 8 <= screen.Bottom) return new Point(x, area.Bottom + 8);
            foreach (var other in Screen.AllScreens)
                if (!other.Bounds.IntersectsWith(area))
                    return new Point(other.WorkingArea.Right - size.Width - 16, other.WorkingArea.Bottom - size.Height - 16);
            return new Point(screen.Right - size.Width - 8, screen.Y + 8);
        }
    }

    sealed class Countdown : FloatingForm
    {
        int remaining;

        Countdown(int seconds)
        {
            remaining = seconds;
            Size = new Size(140, 140);
            FitToScaling();
            Opacity = 0.88;
            var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(screen.X + (screen.Width - Width) / 2, screen.Y + (screen.Height - Height) / 2);
            DoubleBuffered = true;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x20 | 0x80000; // click-through, so menus can be opened during the delay
                return cp;
            }
        }

        // Returns false when the user cancels with Esc.
        public static async Task<bool> Run(int seconds)
        {
            if (seconds <= 0) return true;
            using (var form = new Countdown(seconds))
            {
                form.Show();
                while (form.remaining > 0)
                {
                    form.Invalidate();
                    for (int i = 0; i < 10; i++)
                    {
                        await Task.Delay(100);
                        if ((CaptureNative.GetAsyncKeyState(CaptureNative.VK_ESCAPE) & 0x8000) != 0) return false;
                    }
                    form.remaining--;
                }
                form.Hide();
            }
            await Task.Delay(150);
            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var big = new Font("Segoe UI Light", 44f))
                TextRenderer.DrawText(g, remaining.ToString(), big, new Rectangle(0, 8, Width, Height - 40), Theme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, L.T("Aufnahme in  •  Esc bricht ab"), Theme.Ui, new Rectangle(0, Height - 40, Width, 24), Theme.Muted,
                TextFormatFlags.HorizontalCenter);
        }
    }

    // Small card after a capture: thumbnail plus quick actions. Closes itself after a few seconds.
    sealed class CapturePreview : FloatingForm
    {
        readonly App app;
        readonly string path, id;
        readonly Timer timer;
        readonly ToolTip tips = new ToolTip();
        int idleTicks;

        public CapturePreview(App app, string path, string id, Bitmap image, WindowDescription target, bool copied)
        {
            this.app = app;
            this.path = path;
            this.id = id;

            const int width = 340, pad = 12;
            var picture = new PictureBox
            {
                Image = Imaging.Fit(image, (int)((width - 2 * pad) * Theme.Scale), (int)(170 * Theme.Scale)),
                SizeMode = PictureBoxSizeMode.CenterImage,
                BackColor = Color.FromArgb(18, 20, 26),
                Location = new Point(pad, pad),
                Size = new Size(width - 2 * pad, 170),
                Cursor = Cursors.Hand
            };
            tips.SetToolTip(picture, L.T("In Screenbook zeigen"));
            picture.Click += delegate { ShowInDashboard(); };

            string subtitle = image.Width + " × " + image.Height + (copied ? L.T("   •   in der Zwischenablage") : "");
            var title = new Label
            {
                Text = string.IsNullOrEmpty(target.Title) ? Path.GetFileName(path) : target.Title,
                Font = Theme.UiBold,
                ForeColor = Theme.Text,
                AutoEllipsis = true,
                Location = new Point(pad, 190),
                Size = new Size(width - 2 * pad, 20)
            };
            var info = new Label
            {
                Text = subtitle,
                ForeColor = Theme.Muted,
                Location = new Point(pad, 210),
                Size = new Size(width - 2 * pad, 18)
            };

            var buttons = new[]
            {
                new FlatIconButton("", L.T("Bearbeiten"), tips),
                new FlatIconButton("", L.T("In die Zwischenablage kopieren"), tips),
                new FlatIconButton("", L.T("Öffnen"), tips),
                new FlatIconButton("", L.T("Im Ordner zeigen"), tips),
                new FlatIconButton("", L.T("In Screenbook zeigen"), tips),
                new FlatIconButton("", L.T("Löschen (Papierkorb)"), tips)
            };
            buttons[0].Click += delegate { app.ShowWindow("edit:" + id); Close(); };
            buttons[1].Click += delegate { CopyToClipboard(); };
            buttons[2].Click += delegate { Run(() => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })); };
            buttons[3].Click += delegate { Run(() => Process.Start("explorer.exe", "/select,\"" + path + "\"")); };
            buttons[4].Click += delegate { ShowInDashboard(); };
            buttons[5].Click += delegate { Delete(); };

            int gap = 8;
            int bw = (width - 2 * pad - gap * (buttons.Length - 1)) / buttons.Length;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Size = new Size(bw, 34);
                buttons[i].Location = new Point(pad + i * (bw + gap), 236);
                Controls.Add(buttons[i]);
            }

            Controls.Add(picture);
            Controls.Add(title);
            Controls.Add(info);
            Size = new Size(width, 236 + 34 + pad);
            FitToScaling();

            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Right - Width - 16, area.Bottom - Height - 16);

            timer = new Timer { Interval = 500 };
            timer.Tick += delegate
            {
                if (Bounds.Contains(Cursor.Position)) idleTicks = 0;
                else if (++idleTicks >= 14) Close();
            };
            timer.Start();
        }

        void Run(Action action)
        {
            try { action(); }
            catch (Exception ex) { app.Notify(Errors.Message(ex), true); }
            Close();
        }

        void CopyToClipboard()
        {
            try
            {
                using (var img = Imaging.Load(path)) Clipboard.SetImage(img);
            }
            catch (Exception ex) { app.Notify(Errors.Message(ex), true); }
            Close();
        }

        void ShowInDashboard()
        {
            app.ShowWindow("select:" + id);
            Close();
        }

        void Delete()
        {
            Run(() => Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin));
            app.Library.RequestScan(200);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                tips.Dispose();
                foreach (Control c in Controls)
                {
                    var pb = c as PictureBox;
                    if (pb != null && pb.Image != null) pb.Image.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}
