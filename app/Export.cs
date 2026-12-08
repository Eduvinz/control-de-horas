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

// Exportar el informe a Word (.docx) y PDF sin librerías externas.
public static class Export
{
    // ---------------- Word (.docx) ----------------
    static string X(string s) => SecurityElement.Escape(s ?? "") ?? "";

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
    sealed class PdfDoc
    {
        const double W = 595, H = 842, M = 36;
        readonly List<StringBuilder> pages = new();
        StringBuilder cur; double y;
        public PdfDoc() { NewPage(); }

        void NewPage() { cur = new StringBuilder(); pages.Add(cur); y = H - M; }

        static string Esc(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in s ?? "")
            {
                char c = ch == '\t' ? ' ' : ch;
                if (c > 255) c = c == '✓' ? '+' : c == '–' || c == '—' || c == '→' ? '-' : '?';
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

        public void Save(string path)
        {
            var enc = Encoding.Latin1;
            var objs = new List<string>();
            int n = pages.Count;
            // 1 catalog, 2 pages, 3 F1, 4 F2, luego (página, contenido) por cada página
            objs.Add("<< /Type /Catalog /Pages 2 0 R >>");
            objs.Add("<< /Type /Pages /Kids [" + string.Join(" ", Enumerable.Range(0, n).Select(i => $"{5 + i * 2} 0 R")) + $"] /Count {n} >>");
            objs.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
            objs.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
            for (int i = 0; i < n; i++)
            {
                objs.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {W} {H}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {6 + i * 2} 0 R >>");
                var body = pages[i].ToString() + $"BT 0.6 0.62 0.66 rg /F1 8 Tf {M} 20 Td ({i + 1} / {n}) Tj ET\n";
                objs.Add($"<< /Length {enc.GetByteCount(body)} >>\nstream\n{body}endstream");
            }
            using var ms = new MemoryStream();
            void Put(string s) { var b = enc.GetBytes(s); ms.Write(b, 0, b.Length); }
            Put("%PDF-1.4\n");
            var offs = new List<long>();
            for (int i = 0; i < objs.Count; i++) { offs.Add(ms.Position); Put($"{i + 1} 0 obj\n{objs[i]}\nendobj\n"); }
            long xref = ms.Position;
            Put($"xref\n0 {objs.Count + 1}\n0000000000 65535 f \n");
            foreach (var o in offs) Put(o.ToString("0000000000") + " 00000 n \n");
            Put($"trailer\n<< /Size {objs.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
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
