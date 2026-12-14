using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Screenbook
{
    // Default frame effects applied whenever an image is copied to the clipboard.
    public class EffectSettings
    {
        public bool Shadow { get; set; }
        public string ShadowStyle { get; set; }   // "br" (bottom right) or "all"
        public bool Rounded { get; set; }
        public bool Border { get; set; }
        public bool Torn { get; set; }

        public EffectSettings() { ShadowStyle = "br"; }

        [System.Web.Script.Serialization.ScriptIgnore]   // derived, not stored in settings.json
        public bool Active { get { return Shadow || Rounded || Border || Torn; } }

        public EffectSettings Copy()
        {
            return new EffectSettings { Shadow = Shadow, ShadowStyle = ShadowStyle, Rounded = Rounded, Border = Border, Torn = Torn };
        }

        public void Normalize()
        {
            if (ShadowStyle != "all") ShadowStyle = "br";
        }
    }

    static class ImageEffects
    {
        // Same geometry as the editor (editor.js: framePathD / applyFrame), so both look alike.
        public static Bitmap Apply(Image src, EffectSettings fx)
        {
            int w = src.Width, h = src.Height;
            int unit = Math.Max(1, (int)Math.Round(Math.Min(w, h) / 900.0, MidpointRounding.AwayFromZero));
            bool shadow = fx != null && fx.Shadow;
            bool all = shadow && fx.ShadowStyle == "all";

            int ml = 0, mt = 0, mr = 0, mb = 0;
            float ox = 0, oy = 0, blur = 0;
            if (shadow && all)
            {
                ml = mt = mr = mb = 22 * unit;
                oy = 4 * unit;
                blur = 16 * unit;
            }
            else if (shadow)
            {
                mr = mb = 14 * unit;
                ox = oy = 6 * unit;
                blur = 10 * unit;
            }

            var output = new Bitmap(w + ml + mr, h + mt + mb, PixelFormat.Format32bppArgb);
            try
            {
                using (var path = FramePath(w, h, fx, unit))
                {
                    if (shadow) DrawShadow(output, path, ml + ox, mt + oy, blur / 2f, 0.35);
                    using (var g = Graphics.FromImage(output))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.TranslateTransform(ml, mt);
                        bool clipped = fx != null && (fx.Rounded || fx.Torn);
                        if (clipped)
                        {
                            // A texture fill gives anti-aliased edges, unlike SetClip.
                            using (var brush = new TextureBrush(src, WrapMode.Clamp))
                                g.FillPath(brush, path);
                        }
                        else
                        {
                            g.DrawImage(src, new Rectangle(0, 0, w, h));
                        }
                        if (fx != null && fx.Border)
                        {
                            using (var pen = new Pen(Color.FromArgb(77, 0, 0, 0), 2f * unit))
                                g.DrawPath(pen, path);
                        }
                    }
                }
                return output;
            }
            catch
            {
                output.Dispose();
                throw;
            }
        }

        static GraphicsPath FramePath(int w, int h, EffectSettings fx, int unit)
        {
            float r = fx != null && fx.Rounded ? Math.Min(12f * unit, Math.Min(w / 4f, h / 4f)) : 0f;
            var p = new GraphicsPath();
            p.StartFigure();
            p.AddLine(r, 0, w - r, 0);
            if (r > 0) p.AddArc(w - 2 * r, 0, 2 * r, 2 * r, 270, 90);
            if (fx != null && fx.Torn)
            {
                // Park-Miller sequence with seed 7, identical to the editor.
                long seed = 7;
                float amp = 7f * unit, step = 11f * unit;
                var last = new PointF(w, r);
                Action<float, float> to = (x, y) => { var next = new PointF(x, y); p.AddLine(last, next); last = next; };
                to(w, h - amp * 0.5f);
                for (float x = w - step; x > 0; x -= step)
                {
                    seed = seed * 16807 % 2147483647;
                    to(x, h - amp * (0.15f + (float)(seed / 2147483647.0) * 0.85f));
                }
                to(0, h - amp * 0.5f);
                p.AddLine(0, h - amp * 0.5f, 0, r);
            }
            else
            {
                p.AddLine(w, r, w, h - r);
                if (r > 0) p.AddArc(w - 2 * r, h - 2 * r, 2 * r, 2 * r, 0, 90);
                p.AddLine(w - r, h, r, h);
                if (r > 0) p.AddArc(0, h - 2 * r, 2 * r, 2 * r, 90, 90);
                p.AddLine(0, h - r, 0, r);
            }
            if (r > 0) p.AddArc(0, 0, 2 * r, 2 * r, 180, 90);
            p.CloseFigure();
            return p;
        }

        // Paints a soft black shadow of the path into the (still empty) output bitmap.
        static void DrawShadow(Bitmap output, GraphicsPath path, float dx, float dy, float sigma, double opacity)
        {
            int W = output.Width, H = output.Height;
            using (var g = Graphics.FromImage(output))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(dx, dy);
                g.FillPath(Brushes.Black, path);
            }
            var rect = new Rectangle(0, 0, W, H);
            var data = output.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                var px = new byte[stride * H];
                Marshal.Copy(data.Scan0, px, 0, px.Length);
                var alpha = new float[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        alpha[y * W + x] = px[y * stride + x * 4 + 3];

                // Three box blurs come close to a Gaussian.
                int radius = Math.Max(1, (int)Math.Round(sigma));
                var tmp = new float[W * H];
                for (int pass = 0; pass < 3; pass++)
                {
                    BoxHorizontal(alpha, tmp, W, H, radius);
                    BoxVertical(tmp, alpha, W, H, radius);
                }

                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * stride + x * 4;
                        px[i] = px[i + 1] = px[i + 2] = 0;
                        px[i + 3] = (byte)Math.Max(0, Math.Min(255, Math.Round(alpha[y * W + x] * opacity)));
                    }
                Marshal.Copy(px, 0, data.Scan0, px.Length);
            }
            finally
            {
                output.UnlockBits(data);
            }
        }

        static void BoxHorizontal(float[] src, float[] dst, int W, int H, int r)
        {
            float scale = 1f / (2 * r + 1);
            for (int y = 0; y < H; y++)
            {
                int row = y * W;
                float sum = 0;
                for (int x = -r; x <= r; x++) sum += x >= 0 && x < W ? src[row + x] : 0;
                for (int x = 0; x < W; x++)
                {
                    dst[row + x] = sum * scale;
                    int add = x + r + 1, sub = x - r;
                    if (add < W) sum += src[row + add];
                    if (sub >= 0) sum -= src[row + sub];
                }
            }
        }

        static void BoxVertical(float[] src, float[] dst, int W, int H, int r)
        {
            float scale = 1f / (2 * r + 1);
            for (int x = 0; x < W; x++)
            {
                float sum = 0;
                for (int y = -r; y <= r; y++) sum += y >= 0 && y < H ? src[y * W + x] : 0;
                for (int y = 0; y < H; y++)
                {
                    dst[y * W + x] = sum * scale;
                    int add = y + r + 1, sub = y - r;
                    if (add < H) sum += src[add * W + x];
                    if (sub >= 0) sum -= src[sub * W + x];
                }
            }
        }

        // Puts the image on the clipboard twice: "PNG" with transparency (Office, Teams, Outlook)
        // and a bitmap on white for programs without PNG support. Must run on an STA thread.
        public static void CopyToClipboard(Image image, EffectSettings fx)
        {
            Bitmap rendered = fx != null && fx.Active ? Apply(image, fx) : null;
            Image source = rendered ?? image;
            try
            {
                using (var png = new MemoryStream())
                using (var flat = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb))
                {
                    source.Save(png, ImageFormat.Png);
                    png.Position = 0;   // otherwise the clipboard gets only zero bytes
                    using (var g = Graphics.FromImage(flat))
                    {
                        g.Clear(Color.White);
                        g.DrawImage(source, new Rectangle(0, 0, flat.Width, flat.Height));
                    }
                    var data = new DataObject();
                    data.SetData("PNG", false, png);
                    data.SetData(DataFormats.Bitmap, true, flat);
                    // Another program may hold the clipboard for a moment (0x800401D0): retry.
                    Clipboard.SetDataObject(data, true, 10, 100);
                }
            }
            finally
            {
                if (rendered != null) rendered.Dispose();
            }
        }

        public static void CopyFileToClipboard(string path, EffectSettings fx)
        {
            using (var image = Imaging.Load(path)) CopyToClipboard(image, fx);
        }
    }
}
