using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;

namespace ScreenshotDashboard
{
    public sealed class GuideStep
    {
        public string ImagePath;
        public string Text;
    }

    // Step-by-step guide from several screenshots: heading per step, the note as text, then the image.
    // Written without libraries: .docx is a zip of XML parts, the PDF is assembled by hand.
    public static class GuideExporter
    {
        public static string OutputFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Screenshot-Anleitungen"); }
        }

        public static string Export(string title, string format, List<GuideStep> steps)
        {
            if (steps.Count == 0) throw new ArgumentException(L.T("Keine Screenshots ausgewählt"));
            if (string.IsNullOrWhiteSpace(title)) title = "Anleitung";
            Directory.CreateDirectory(OutputFolder);

            var invalid = new HashSet<char>(Path.GetInvalidFileNameChars());
            string safe = new string(title.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
            if (safe.Length > 80) safe = safe.Substring(0, 80);
            string ext = format == "pdf" ? ".pdf" : ".docx";
            string path = Path.Combine(OutputFolder, safe + ext);
            for (int i = 2; File.Exists(path); i++) path = Path.Combine(OutputFolder, safe + " (" + i + ")" + ext);

            if (format == "pdf") WritePdf(path, title, steps);
            else WriteDocx(path, title, steps);
            return path;
        }

        static string Subtitle(int count)
        {
            return DateTime.Now.ToString(L.English ? "d MMMM yyyy" : "dd.MM.yyyy", L.Culture) + "  ·  " + count + (count == 1 ? L.T(" Schritt") : L.T(" Schritte"));
        }

        // --- Word ----------------------------------------------------------------------

        const long EmuPerPixel = 9525;
        const long MaxWidthEmu = 9638L * 635;     // page width minus 2 cm margins, twips -> EMU
        const long MaxHeightEmu = 12500L * 635;

        static void WriteDocx(string path, string title, List<GuideStep> steps)
        {
            var body = new StringBuilder();
            body.Append(Paragraph(title, true, 40, "1F2937", 60));
            body.Append(Paragraph(Subtitle(steps.Count), false, 20, "6B7280", 360));

            var rels = new StringBuilder();
            using (var fs = new FileStream(path, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                for (int i = 0; i < steps.Count; i++)
                {
                    int n = i + 1;
                    body.Append(Paragraph(L.T("Schritt ") + n, true, 28, "1D4ED8", 80));
                    if (!string.IsNullOrWhiteSpace(steps[i].Text)) body.Append(Paragraph(steps[i].Text.Trim(), false, 22, "111827", 120));

                    int w, h;
                    string ext;
                    byte[] data = ImageBytes(steps[i].ImagePath, out w, out h, out ext);
                    string media = "image" + n + "." + ext;
                    AddEntry(zip, "word/media/" + media, data);
                    rels.AppendFormat("<Relationship Id=\"rId{0}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"media/{1}\"/>", n, media);

                    long cx = Math.Min(w * EmuPerPixel, MaxWidthEmu);
                    long cy = (long)(cx * (double)h / w);
                    if (cy > MaxHeightEmu)
                    {
                        cx = (long)(cx * (double)MaxHeightEmu / cy);
                        cy = MaxHeightEmu;
                    }
                    body.Append(ImageParagraph(n, cx, cy));
                }

                body.Append("<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1134\" w:right=\"1134\" w:bottom=\"1134\" w:left=\"1134\" w:header=\"708\" w:footer=\"708\" w:gutter=\"0\"/></w:sectPr>");

                AddEntry(zip, "[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                    "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                    "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                    "<Default Extension=\"png\" ContentType=\"image/png\"/>" +
                    "<Default Extension=\"jpg\" ContentType=\"image/jpeg\"/>" +
                    "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>" +
                    "</Types>");
                AddEntry(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>" +
                    "</Relationships>");
                AddEntry(zip, "word/_rels/document.xml.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" + rels + "</Relationships>");
                AddEntry(zip, "word/document.xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\" " +
                    "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\" " +
                    "xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\" " +
                    "xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" " +
                    "xmlns:pic=\"http://schemas.openxmlformats.org/drawingml/2006/picture\">" +
                    "<w:body>" + body + "</w:body></w:document>");
            }
        }

        static string Paragraph(string text, bool bold, int halfPoints, string color, int spacingAfter)
        {
            var sb = new StringBuilder();
            sb.AppendFormat("<w:p><w:pPr><w:spacing w:after=\"{0}\"/></w:pPr><w:r><w:rPr><w:rFonts w:ascii=\"Segoe UI\" w:hAnsi=\"Segoe UI\"/>{1}<w:color w:val=\"{2}\"/><w:sz w:val=\"{3}\"/></w:rPr>",
                spacingAfter, bold ? "<w:b/>" : "", color, halfPoints);
            string[] lines = text.Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) sb.Append("<w:br/>");
                sb.Append("<w:t xml:space=\"preserve\">").Append(SecurityElement.Escape(lines[i])).Append("</w:t>");
            }
            sb.Append("</w:r></w:p>");
            return sb.ToString();
        }

        static string ImageParagraph(int n, long cx, long cy)
        {
            return string.Format(
                "<w:p><w:pPr><w:spacing w:after=\"360\"/></w:pPr><w:r><w:drawing>" +
                "<wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent cx=\"{1}\" cy=\"{2}\"/>" +
                "<wp:docPr id=\"{0}\" name=\"Bild {0}\"/>" +
                "<wp:cNvGraphicFramePr><a:graphicFrameLocks noChangeAspect=\"1\"/></wp:cNvGraphicFramePr>" +
                "<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic>" +
                "<pic:nvPicPr><pic:cNvPr id=\"{0}\" name=\"Bild {0}\"/><pic:cNvPicPr/></pic:nvPicPr>" +
                "<pic:blipFill><a:blip r:embed=\"rId{0}\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>" +
                "<pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{1}\" cy=\"{2}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom>" +
                "<a:ln w=\"6350\"><a:solidFill><a:srgbClr val=\"D1D5DB\"/></a:solidFill></a:ln></pic:spPr>" +
                "</pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>", n, cx, cy);
        }

        static byte[] ImageBytes(string path, out int w, out int h, out string ext)
        {
            string e = Path.GetExtension(path).ToLowerInvariant();
            using (var img = Imaging.Load(path))
            {
                w = img.Width;
                h = img.Height;
                if (e == ".png" || e == ".jpg" || e == ".jpeg")
                {
                    ext = e == ".png" ? "png" : "jpg";
                    return File.ReadAllBytes(path);
                }
                ext = "png";
                using (var ms = new MemoryStream())
                {
                    img.Save(ms, ImageFormat.Png);
                    return ms.ToArray();
                }
            }
        }

        static void AddEntry(ZipArchive zip, string name, string text)
        {
            AddEntry(zip, name, new UTF8Encoding(false).GetBytes(text));
        }

        static void AddEntry(ZipArchive zip, string name, byte[] data)
        {
            var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (var s = entry.Open()) s.Write(data, 0, data.Length);
        }

        // --- PDF -----------------------------------------------------------------------

        const float PageW = 595.28f, PageH = 841.89f, Margin = 50f;
        static readonly Encoding WinAnsi = Encoding.GetEncoding(1252);

        sealed class PdfPage
        {
            public readonly StringBuilder Content = new StringBuilder();
            public readonly List<int> Images = new List<int>();
        }

        sealed class PdfImage
        {
            public byte[] Jpeg;
            public int W, H;
        }

        static void WritePdf(string path, string title, List<GuideStep> steps)
        {
            var pages = new List<PdfPage>();
            var images = new List<PdfImage>();
            PdfPage page = null;
            float y = 0;
            float contentW = PageW - 2 * Margin;

            Action newPage = () =>
            {
                page = new PdfPage();
                pages.Add(page);
                y = PageH - Margin;
            };
            newPage();

            y = DrawText(page, title, "F2", 22, 0.12f, contentW, y) - 4;
            y = DrawText(page, Subtitle(steps.Count), "F1", 10, 0.45f, contentW, y) - 18;

            for (int i = 0; i < steps.Count; i++)
            {
                string note = (steps[i].Text ?? "").Trim();
                var noteLines = note.Length > 0 ? Wrap(note, 11, contentW) : new List<string>();
                float headerHeight = 22 + noteLines.Count * 15 + 8;
                if (y - headerHeight - 80 < Margin) newPage();

                y = DrawText(page, L.T("Schritt ") + (i + 1), "F2", 14, 0.11f, contentW, y) - 2;
                foreach (string line in noteLines) y = DrawLine(page, line, "F1", 11, 0.1f, y, 15);
                y -= 8;

                using (var src = Imaging.Load(steps[i].ImagePath))
                {
                    float scale = Math.Min(contentW / src.Width, 0.75f);   // 96 dpi pixels -> points, never upscale
                    float drawW = src.Width * scale;
                    int done = 0;
                    while (done < src.Height)
                    {
                        float available = y - Margin;
                        int rows = (int)Math.Min(src.Height - done, Math.Floor(available / scale));
                        if (rows < Math.Min(60, src.Height - done))
                        {
                            newPage();
                            continue;
                        }
                        // Tall scrolling captures continue on the next page.
                        using (var part = ScreenGrab.Crop(src, new Rectangle(0, done, src.Width, rows)))
                        using (var ms = new MemoryStream())
                        {
                            Imaging.SaveJpeg(part, ms, 88);
                            images.Add(new PdfImage { Jpeg = ms.ToArray(), W = part.Width, H = part.Height });
                        }
                        int imageIndex = images.Count - 1;
                        float drawH = rows * scale;
                        y -= drawH;
                        page.Images.Add(imageIndex);
                        page.Content.AppendFormat(CultureInfo.InvariantCulture,
                            "q 0.82 G 0.5 w {0:0.##} {1:0.##} {2:0.##} {3:0.##} re S Q q {2:0.##} 0 0 {3:0.##} {0:0.##} {1:0.##} cm /Im{4} Do Q\n",
                            Margin, y, drawW, drawH, imageIndex);
                        done += rows;
                    }
                }
                y -= 26;
            }

            WritePdfFile(path, pages, images);
        }

        static float DrawText(PdfPage page, string text, string font, float size, float gray, float width, float y)
        {
            foreach (string line in Wrap(text, size, width))
                y = DrawLine(page, line, font, size, gray, y, size * 1.3f);
            return y;
        }

        static float DrawLine(PdfPage page, string line, string font, float size, float gray, float y, float leading)
        {
            y -= leading;
            page.Content.AppendFormat(CultureInfo.InvariantCulture, "BT {0:0.##} g /{1} {2:0.##} Tf {3:0.##} {4:0.##} Td ({5}) Tj ET\n",
                gray, font, size, Margin, y + leading * 0.25f, PdfString(line));
            return y;
        }

        // Average Helvetica glyph width is about half the font size; good enough for wrapping notes.
        static List<string> Wrap(string text, float size, float width)
        {
            int maxChars = Math.Max(10, (int)(width / (size * 0.5f)));
            var result = new List<string>();
            foreach (string paragraph in text.Replace("\r", "").Split('\n'))
            {
                string line = "";
                foreach (string word in paragraph.Split(' '))
                {
                    if (line.Length > 0 && line.Length + 1 + word.Length > maxChars)
                    {
                        result.Add(line);
                        line = word;
                    }
                    else line = line.Length == 0 ? word : line + " " + word;
                }
                result.Add(line);
            }
            return result;
        }

        static string PdfString(string s)
        {
            var bytes = WinAnsi.GetBytes(s);
            var sb = new StringBuilder();
            foreach (byte b in bytes)
            {
                if (b == '(' || b == ')' || b == '\\') sb.Append('\\').Append((char)b);
                else if (b < 32 || b > 126) sb.Append('\\').Append(Convert.ToString(b, 8).PadLeft(3, '0'));
                else sb.Append((char)b);
            }
            return sb.ToString();
        }

        static void WritePdfFile(string path, List<PdfPage> pages, List<PdfImage> images)
        {
            // Object numbers: 1 catalog, 2 pages, 3 F1, 4 F2, then images, then page + content pairs.
            int firstImage = 5;
            int firstPage = firstImage + images.Count;
            var offsets = new List<long>();
            using (var fs = new FileStream(path, FileMode.CreateNew))
            {
                Action<string> write = s => { var b = WinAnsi.GetBytes(s); fs.Write(b, 0, b.Length); };
                Action<int> begin = n => { while (offsets.Count < n) offsets.Add(0); offsets[n - 1] = fs.Position; write(n + " 0 obj\n"); };

                write("%PDF-1.4\n%âãÏÓ\n");
                begin(1);
                write("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
                begin(2);
                var kids = string.Join(" ", Enumerable.Range(0, pages.Count).Select(i => (firstPage + i * 2) + " 0 R"));
                write("<< /Type /Pages /Count " + pages.Count + " /Kids [" + kids + "] >>\nendobj\n");
                begin(3);
                write("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n");
                begin(4);
                write("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>\nendobj\n");

                for (int i = 0; i < images.Count; i++)
                {
                    var img = images[i];
                    begin(firstImage + i);
                    write("<< /Type /XObject /Subtype /Image /Width " + img.W + " /Height " + img.H +
                          " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " + img.Jpeg.Length + " >>\nstream\n");
                    fs.Write(img.Jpeg, 0, img.Jpeg.Length);
                    write("\nendstream\nendobj\n");
                }

                for (int i = 0; i < pages.Count; i++)
                {
                    int pageObj = firstPage + i * 2, contentObj = pageObj + 1;
                    var xobjects = string.Join(" ", pages[i].Images.Distinct().Select(n => "/Im" + n + " " + (firstImage + n) + " 0 R"));
                    begin(pageObj);
                    write("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + PageW.ToString(CultureInfo.InvariantCulture) + " " +
                          PageH.ToString(CultureInfo.InvariantCulture) + "] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> /XObject << " +
                          xobjects + " >> >> /Contents " + contentObj + " 0 R >>\nendobj\n");
                    var content = WinAnsi.GetBytes(pages[i].Content.ToString());
                    begin(contentObj);
                    write("<< /Length " + content.Length + " >>\nstream\n");
                    fs.Write(content, 0, content.Length);
                    write("\nendstream\nendobj\n");
                }

                long xref = fs.Position;
                write("xref\n0 " + (offsets.Count + 1) + "\n0000000000 65535 f \n");
                foreach (long off in offsets) write(off.ToString("D10") + " 00000 n \n");
                write("trailer\n<< /Size " + (offsets.Count + 1) + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
            }
        }
    }
}
