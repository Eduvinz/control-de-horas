using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;

namespace ControlDeHoras;

public class ReportData
{
    public string Title = "", Range = "", Summary = "", Generated = "";
    public (string Title, string[] Header, double[] Weights, List<string[]> Rows)[] Tables = Array.Empty<(string, string[], double[], List<string[]>)>();
}

// Export the report to Word (.docx) and PDF without external libraries.
public static class Export
{
    // ---------------- Word (.docx) ----------------
    // control characters (pasted from other programs) would make Word reject the file
    internal static string X(string s) => SecurityElement.Escape(new string((s ?? "").Where((c, i) => XmlOk(s, i)).ToArray())) ?? "";
    static bool XmlOk(string s, int i) => System.Xml.XmlConvert.IsXmlChar(s[i])
        || (i + 1 < s.Length && char.IsSurrogatePair(s[i], s[i + 1])) || (i > 0 && char.IsSurrogatePair(s[i - 1], s[i]));

    // euro sign, curly quotes, dashes... exist in the PDF font under other codes
    internal static char WinAnsi(char c) => c switch
    {
        '€' => '\u0080', '…' => '\u0085', '‘' => '\u0091', '’' => '\u0092', '“' => '\u0093',
        '”' => '\u0094', '•' => '\u0095', '–' => '\u0096', '—' => '\u0097', _ => c
    };

    static string Para(string text, int sizeHalfPts, bool bold, string color = "000000", int after = 80) =>
        $"<w:p><w:pPr><w:spacing w:after=\"{after}\"/></w:pPr><w:r><w:rPr>{(bold ? "<w:b/>" : "")}<w:color w:val=\"{color}\"/><w:sz w:val=\"{sizeHalfPts}\"/></w:rPr><w:t xml:space=\"preserve\">{X(text)}</w:t></w:r></w:p>";

    public static void Docx(string path, ReportData d)
    {
        const int total = 10466;
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>");
        sb.Append(Para(d.Title, 40, true, "1F2937", 40));
        sb.Append(Para(d.Range, 22, false, "6B7280", 20));
        sb.Append(Para(d.Summary, 24, true, "1F2937", 200));
        foreach (var t in d.Tables)
        {
            sb.Append(Para(t.Title, 28, true, "2F4F9E", 80));
            var w = t.Weights.Select(x => (int)(total * x / t.Weights.Sum())).ToArray();
            sb.Append("<w:tbl><w:tblPr><w:tblW w:w=\"0\" w:type=\"auto\"/><w:tblBorders>");
            foreach (var b in new[] { "top", "left", "bottom", "right", "insideH", "insideV" })
                sb.Append($"<w:{b} w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"C8CCD4\"/>");
            sb.Append("</w:tblBorders><w:tblCellMar><w:left w:w=\"80\" w:type=\"dxa\"/><w:right w:w=\"80\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr><w:tblGrid>");
            foreach (var c in w) sb.Append($"<w:gridCol w:w=\"{c}\"/>");
            sb.Append("</w:tblGrid>");
            void Row(string[] cells, bool head)
            {
                sb.Append("<w:tr>");
                for (int i = 0; i < w.Length; i++)
                {
                    sb.Append($"<w:tc><w:tcPr><w:tcW w:w=\"{w[i]}\" w:type=\"dxa\"/>{(head ? "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"E8ECF5\"/>" : "")}</w:tcPr>");
                    foreach (var line in (i < cells.Length ? cells[i] : "").Split('\n'))
                        sb.Append($"<w:p><w:pPr><w:spacing w:after=\"20\"/></w:pPr><w:r><w:rPr>{(head ? "<w:b/>" : "")}<w:sz w:val=\"18\"/></w:rPr><w:t xml:space=\"preserve\">{X(line)}</w:t></w:r></w:p>");
                    sb.Append("</w:tc>");
                }
                sb.Append("</w:tr>");
            }
            Row(t.Header, true);
            foreach (var r in t.Rows) Row(r, false);
            sb.Append("</w:tbl>");
            sb.Append(Para("", 12, false));
        }
        sb.Append(Para(d.Generated, 16, false, "9CA3AF", 0));
        sb.Append("<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"720\" w:right=\"720\" w:bottom=\"720\" w:left=\"720\" w:header=\"400\" w:footer=\"400\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>");

        if (File.Exists(path)) File.Delete(path);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        void Add(string name, string content)
        {
            var e = zip.CreateEntry(name);
            using var s = new StreamWriter(e.Open(), new UTF8Encoding(false)); s.Write(content);
        }
        Add("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
        Add("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
        Add("word/document.xml", sb.ToString());
    }

    // ---------------- PDF (Helvetica, A4) ----------------
    internal sealed class PdfDoc
    {
        const double W = 595, H = 842, M = 36;
        readonly List<StringBuilder> pages = new();
        readonly List<SortedSet<int>> pageImages = new();
        readonly List<(byte[] Data, int W, int H)> images = new();
        StringBuilder cur; double y;
        public PdfDoc() { NewPage(); }

        void NewPage() { cur = new StringBuilder(); pages.Add(cur); pageImages.Add(new SortedSet<int>()); y = H - M; }

        static string Esc(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in s ?? "")
            {
                char c = ch == '\t' ? ' ' : WinAnsi(ch);
                if (c > 255) c = c == '✓' ? '+' : c == '→' ? '-' : '?';
                if (c < 32) c = ' ';
                if (c == '\\' || c == '(' || c == ')') sb.Append('\\');
                sb.Append(c);
            }
            return sb.ToString();
        }

        void Text(string t, double x, double size, bool bold, string rgb = "0 0 0")
        {
            cur.Append($"BT {rgb} rg /{(bold ? "F2" : "F1")} {size.ToString("0.##", CultureInfo.InvariantCulture)} Tf {x.ToString("0.##", CultureInfo.InvariantCulture)} {y.ToString("0.##", CultureInfo.InvariantCulture)} Td ({Esc(t)}) Tj ET\n");
        }

        static List<string> Wrap(string text, double width, double size)
        {
            int max = Math.Max(4, (int)(width / (size * 0.5)));
            var res = new List<string>();
            foreach (var para in (text ?? "").Replace("\r", "").Split('\n'))
            {
                var line = "";
                foreach (var word in para.Split(' '))
                {
                    var w = word;
                    while (w.Length > max) { if (line.Length > 0) { res.Add(line); line = ""; } res.Add(w.Substring(0, max)); w = w.Substring(max); }
                    if (line.Length == 0) line = w;
                    else if (line.Length + 1 + w.Length <= max) line += " " + w;
                    else { res.Add(line); line = w; }
                }
                res.Add(line);
            }
            return res;
        }

        public void Heading(string t, double size, string rgb, double after)
        {
            if (y - size < M + 40) NewPage();
            y -= size; Text(t, M, size, true, rgb); y -= after;
        }

        public void Paragraph(string t, double size, bool bold, string rgb, double after)
        {
            foreach (var l in Wrap(t, W - 2 * M, size)) { if (y - size < M) NewPage(); y -= size * 1.2; Text(l, M, size, bold, rgb); }
            y -= after;
        }

        public void Table(string[] header, double[] weights, List<string[]> rows)
        {
            double tw = W - 2 * M, sum = weights.Sum();
            var widths = weights.Select(x => tw * x / sum).ToArray();
            var xs = new double[widths.Length]; double acc = M;
            for (int i = 0; i < widths.Length; i++) { xs[i] = acc; acc += widths[i]; }
            const double sz = 8.5, lh = sz * 1.3;

            void Row(string[] cells, bool head)
            {
                var wr = widths.Select((w, i) => Wrap(i < cells.Length ? cells[i] : "", w - 8, sz)).ToList();
                double h = wr.Max(l => l.Count) * lh + 6;
                if (y - h < M) { NewPage(); if (!head) Row(header, true); }
                if (head) cur.Append($"0.91 0.93 0.96 rg {M.ToString("0.##", CultureInfo.InvariantCulture)} {(y - h).ToString("0.##", CultureInfo.InvariantCulture)} {tw.ToString("0.##", CultureInfo.InvariantCulture)} {h.ToString("0.##", CultureInfo.InvariantCulture)} re f\n");
                double top = y;
                for (int i = 0; i < widths.Length; i++)
                {
                    y = top - 3;
                    foreach (var l in wr[i]) { y -= lh; Text(l, xs[i] + 4, sz, head); }
                }
                y = top - h;
                cur.Append($"0.78 0.80 0.83 RG 0.5 w {M.ToString("0.##", CultureInfo.InvariantCulture)} {y.ToString("0.##", CultureInfo.InvariantCulture)} m {(M + tw).ToString("0.##", CultureInfo.InvariantCulture)} {y.ToString("0.##", CultureInfo.InvariantCulture)} l S\n");
            }
            Row(header, true);
            foreach (var r in rows) Row(r, false);
            y -= 12;
        }


        // ----- primitives used by the invoice layout -----
        static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        public double Left => M;
        public double ContentWidth => W - 2 * M;
        public void Down(double d) { y -= d; }
        public void Need(double h) { if (y - h < M) NewPage(); }

        public void TwoColumns(string t1, string b1, string t2, string b2)
        {
            double cw = ContentWidth / 2 - 10, sz = 10;
            var l1 = Wrap(b1, cw, sz); var l2 = Wrap(b2, cw, sz);
            double h = 14 + Math.Max(l1.Count, l2.Count) * sz * 1.3 + 6;
            Need(h);
            double top = y;
            y = top - 9; Text(t1, M, 8, true, "0.42 0.45 0.5"); y = top - 9; Text(t2, M + cw + 20, 8, true, "0.42 0.45 0.5");
            y = top - 14; foreach (var l in l1) { y -= sz * 1.3; Text(l, M, sz, false); }
            y = top - 14; foreach (var l in l2) { y -= sz * 1.3; Text(l, M + cw + 20, sz, false); }
            y = top - h;
        }

        public void TotalRight(string label, string value)
        {
            Need(30);
            y -= 18;
            string line = label + "   " + value;
            double x = W - M - line.Length * 12 * 0.55;
            Text(line, x, 12, true, "0.12 0.16 0.22");
            y -= 14;
        }

        // shaded title band for a task block
        public void Band(string left, string right)
        {
            Need(30);
            double h = 22;
            cur.Append($"0.90 0.92 0.95 rg {N(M)} {N(y - h)} {N(ContentWidth)} {N(h)} re f\n");
            cur.Append($"0.12 0.16 0.22 rg {N(M)} {N(y - h)} 3 {N(h)} re f\n");
            double b = y - 15;
            double saveY = y; y = b;
            Text(left, M + 10, 11.5, true, "0.07 0.09 0.12");
            if (!string.IsNullOrEmpty(right)) Text(right, W - M - 8 - right.Length * 9 * 0.52, 9, false, "0.35 0.38 0.43");
            y = saveY - h - 5;
        }

        public void Rule()
        {
            y -= 6;
            cur.Append($"0.78 0.80 0.83 RG 0.5 w {N(M)} {N(y)} m {N(M + ContentWidth)} {N(y)} l S\n");
            y -= 10;
        }

        // full-page picture (used when the text needs characters the built-in PDF font cannot draw, e.g. Japanese)
        bool rasterStarted;
        public void AddRasterPage(byte[] jpg, int w, int h)
        {
            if (rasterStarted) NewPage();
            rasterStarted = true;
            int id = AddImage(jpg, w, h);
            cur.Append($"q {N(W)} 0 0 {N(H)} 0 0 cm /Im{id} Do Q\n");
            pageImages[pages.Count - 1].Add(id);
        }

        public int AddImage(byte[] jpg, int w, int h) { images.Add((jpg, w, h)); return images.Count - 1; }

        public void ImageGrid(List<int> ids)
        {
            double cw = (ContentWidth - 12) / 2;
            for (int i = 0; i < ids.Count; i += 2)
            {
                var row = ids.Skip(i).Take(2).ToList();
                var sizes = row.Select(id =>
                {
                    var im = images[id]; double w = cw, h = im.H * w / im.W;
                    if (h > 200) { h = 200; w = im.W * h / im.H; }
                    return (w, h);
                }).ToList();
                double rowH = sizes.Max(z => z.h);
                Need(rowH + 8);
                for (int k = 0; k < row.Count; k++)
                {
                    double x = M + k * (cw + 12), yb = y - sizes[k].h;
                    cur.Append($"q {N(sizes[k].w)} 0 0 {N(sizes[k].h)} {N(x)} {N(yb)} cm /Im{row[k]} Do Q\n");
                    pageImages[pages.Count - 1].Add(row[k]);
                }
                y -= rowH + 8;
            }
        }

        public void Save(string path)
        {
            var enc = Encoding.Latin1;
            byte[] B(string t) => enc.GetBytes(t);
            var objs = new List<byte[]>();
            int n = pages.Count, imgBase = 5 + 2 * n;
            // 1 catalog, 2 pages, 3 F1, 4 F2, then (page, content) for each page, then the images
            objs.Add(B("<< /Type /Catalog /Pages 2 0 R >>"));
            objs.Add(B("<< /Type /Pages /Kids [" + string.Join(" ", Enumerable.Range(0, n).Select(i => $"{5 + i * 2} 0 R")) + $"] /Count {n} >>"));
            objs.Add(B("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
            objs.Add(B("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"));
            for (int i = 0; i < n; i++)
            {
                string xo = pageImages[i].Count == 0 ? "" : " /XObject << " + string.Join(" ", pageImages[i].Select(k => $"/Im{k} {imgBase + k} 0 R")) + " >>";
                objs.Add(B($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {W} {H}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >>{xo} >> /Contents {6 + i * 2} 0 R >>"));
                var body = pages[i].ToString() + $"BT 0.6 0.62 0.66 rg /F1 8 Tf {M} 20 Td ({i + 1} / {n}) Tj ET\n";
                objs.Add(B($"<< /Length {enc.GetByteCount(body)} >>\nstream\n{body}endstream"));
            }
            foreach (var im in images)
            {
                var head = B($"<< /Type /XObject /Subtype /Image /Width {im.W} /Height {im.H} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {im.Data.Length} >>\nstream\n");
                objs.Add(head.Concat(im.Data).Concat(B("\nendstream")).ToArray());
            }
            using var ms = new MemoryStream();
            void Put(byte[] b) => ms.Write(b, 0, b.Length);
            Put(B("%PDF-1.4\n"));
            var offs = new List<long>();
            for (int i = 0; i < objs.Count; i++) { offs.Add(ms.Position); Put(B($"{i + 1} 0 obj\n")); Put(objs[i]); Put(B("\nendobj\n")); }
            long xref = ms.Position;
            Put(B($"xref\n0 {objs.Count + 1}\n0000000000 65535 f \n"));
            foreach (var o in offs) Put(B(o.ToString("0000000000") + " 00000 n \n"));
            Put(B($"trailer\n<< /Size {objs.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n"));
            File.WriteAllBytes(path, ms.ToArray());
        }
    }

    public static void Pdf(string path, ReportData d)
    {
        var p = new PdfDoc();
        p.Heading(d.Title, 20, "0.12 0.16 0.22", 4);
        p.Paragraph(d.Range, 10, false, "0.42 0.45 0.5", 4);
        p.Paragraph(d.Summary, 11, true, "0.12 0.16 0.22", 12);
        foreach (var t in d.Tables)
        {
            p.Heading(t.Title, 13, "0.18 0.31 0.62", 6);
            p.Table(t.Header, t.Weights, t.Rows);
        }
        p.Paragraph(d.Generated, 8, false, "0.6 0.62 0.66", 0);
        p.Save(path);
    }
}
