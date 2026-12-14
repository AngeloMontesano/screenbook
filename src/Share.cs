using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Screenbook
{
    static class OutlookMail
    {
        // Opens a new Outlook mail with the screenshots attached (classic Outlook via COM automation).
        public static void Compose(string subject, IEnumerable<string> attachments)
        {
            Type type = Type.GetTypeFromProgID("Outlook.Application");
            if (type == null)
                throw new InvalidOperationException(L.T("Outlook (klassisch) ist nicht installiert. Das neue Outlook unterstützt das Anhängen per Programm nicht."));
            object outlook = Activator.CreateInstance(type);
            object mail = Invoke(outlook, "CreateItem", BindingFlags.InvokeMethod, 0);
            Invoke(mail, "Subject", BindingFlags.SetProperty, subject);
            object list = Invoke(mail, "Attachments", BindingFlags.GetProperty);
            foreach (string path in attachments) Invoke(list, "Add", BindingFlags.InvokeMethod, path);
            Invoke(mail, "Display", BindingFlags.InvokeMethod, false);
        }

        static object Invoke(object target, string name, BindingFlags kind, params object[] args)
        {
            return target.GetType().InvokeMember(name, kind, null, target, args);
        }
    }

    // A screenshot that floats above all windows: drag to move, wheel to zoom, Ctrl+wheel for transparency.
    sealed class PinWindow : Form
    {
        readonly Image image;
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        float zoom;
        Point dragStart;
        bool dragging;
        readonly string id;   // for the effects this image gets when copied

        public PinWindow(string path, string title, string id = null)
        {
            this.id = id;
            image = Imaging.Load(path);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = true;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Text = L.T("Angeheftet: ") + title;
            Icon = AppIcon.ForTray();
            DoubleBuffered = true;
            BackColor = Color.FromArgb(30, 32, 40);

            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            zoom = Math.Min(1f, Math.Min(area.Width * 0.5f / image.Width, area.Height * 0.6f / image.Height));
            ApplySize();
            Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);

            menu.Items.Add(L.T("In die Zwischenablage kopieren"), null, delegate { CopyImage(); });
            menu.Items.Add(L.T("Originalgröße (100 %)"), null, delegate { zoom = 1f; ApplySize(); });
            var opacity = new ToolStripMenuItem("Deckkraft");
            foreach (int p in new[] { 100, 85, 70, 50, 30 })
            {
                int value = p;
                opacity.DropDownItems.Add(p + " %", null, delegate { Opacity = value / 100.0; });
            }
            menu.Items.Add(opacity);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L.T("Schließen (Esc)"), null, delegate { Close(); });
            ContextMenuStrip = menu;
            KeyPreview = true;
        }

        void ApplySize()
        {
            var center = new Point(Left + Width / 2, Top + Height / 2);
            bool placed = Width > 0;
            Size = new Size(Math.Max(40, (int)(image.Width * zoom)) + 2, Math.Max(30, (int)(image.Height * zoom)) + 2);
            if (placed) Location = new Point(center.X - Width / 2, center.Y - Height / 2);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.InterpolationMode = zoom < 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
            e.Graphics.DrawImage(image, new Rectangle(1, 1, Width - 2, Height - 2));
            using (var pen = new Pen(Color.FromArgb(96, 165, 250), 1f))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                dragging = true;
                dragStart = e.Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) Location = new Point(Left + e.X - dragStart.X, Top + e.Y - dragStart.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e) { dragging = false; }

        protected override void OnMouseDoubleClick(MouseEventArgs e) { Close(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if ((ModifierKeys & Keys.Control) != 0)
            {
                Opacity = Math.Max(0.2, Math.Min(1.0, Opacity + (e.Delta > 0 ? 0.1 : -0.1)));
                return;
            }
            zoom = Math.Max(0.05f, Math.Min(4f, zoom * (e.Delta > 0 ? 1.1f : 1 / 1.1f)));
            ApplySize();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            else if (e.Control && e.KeyCode == Keys.C) CopyImage();
        }

        void CopyImage()
        {
            try
            {
                var app = App.Current;
                ImageEffects.CopyToClipboard(image, app == null ? null : app.EffectsFor(id));
            }
            catch (Exception ex)
            {
                Errors.Log(ex, "Clipboard");
                MessageBox.Show(this, Errors.Message(ex), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                image.Dispose();
                menu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
