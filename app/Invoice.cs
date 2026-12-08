using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ControlDeHoras;

public class InvoiceOptions
{
    public string From = "", To = "", Number = "", Note = "";
    public bool Prices = true, Photos = true, Notes = true;
}

public class WorkItem
{
    public string Title = "", Days = "", Hours = "", Amount = "", Notes = "";
    public List<string> Links = new();
    public List<string> Photos = new();
}

public class InvoiceData
{
    public InvoiceOptions Opt;
    public string Title = "", Number = "", Date = "", Period = "", TotalLabel = "", TotalText = "";
    public string[] LineHeader = Array.Empty<string>();
    public double[] LineWeights = Array.Empty<double>();
    public List<string[]> Lines = new();
    public List<WorkItem> Work = new();
}

// Invoice / full work report: tasks done, notes, links and photos. Built in memory, previewed in the app,
// and exported to PDF, Word (.docx) or printed. No Word is needed.
public static class Invoice
{
    static string Dec(double v) => v.ToString("0.00", Lang.Culture);

    public static InvoiceData Build(IEnumerable<Entry> rep, List<Todo> todos, string cur, string period, InvoiceOptions o)
    {
        var d = new InvoiceData
        {
            Opt = o,
            Title = Lang.T(o.Prices ? "INVOICE" : "WORK REPORT"),
            Number = o.Number,
            Date = DateTime.Today.ToString("yyyy-MM-dd"),
            Period = period
        };
        var groups = rep.GroupBy(x => x.Task.Trim(), StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Min(x => x.Start)).ToList();
        double totSec = 0, totMon = 0;
        foreach (var g in groups)
        {
            double sec = g.Sum(x => x.Seconds), mon = g.Sum(x => x.Seconds / 3600 * x.Rate), hrs = sec / 3600;
            totSec += sec; totMon += mon;
            var days = string.Join(", ", g.Select(x => x.Start.Date).Distinct().OrderBy(x => x).Select(x => x.ToString("yyyy-MM-dd")));
            var todo = todos.FirstOrDefault(t => string.Equals(t.Text, g.Key, StringComparison.OrdinalIgnoreCase));
            d.Lines.Add(o.Prices
                ? new[] { g.Key, Dec(hrs), hrs > 0 ? Fmt.Money(mon / hrs, cur) + "/h" : "", Fmt.Money(mon, cur) }
                : new[] { g.Key, days, Dec(hrs) });
            d.Work.Add(new WorkItem
            {
                Title = g.Key, Days = days, Hours = Fmt.Hm(sec), Amount = Fmt.Money(mon, cur),
                Notes = o.Notes ? (todo?.Notes ?? "").Trim() : "",
                Links = o.Notes ? (todo?.Links.Where(l => !string.IsNullOrWhiteSpace(l)).ToList() ?? new List<string>()) : new List<string>(),
                Photos = o.Photos ? (todo?.Photos.Where(File.Exists).ToList() ?? new List<string>()) : new List<string>()
            });
        }
        if (o.Prices)
        {
            d.LineHeader = new[] { Lang.T("Description"), Lang.T("Hours"), Lang.T("Rate"), Lang.T("Amount") };
            d.LineWeights = new[] { 5.0, 1.2, 1.6, 1.8 };
            d.TotalLabel = Lang.T("Total"); d.TotalText = Fmt.Money(totMon, cur);
        }
        else
        {
            d.LineHeader = new[] { Lang.T("Task"), Lang.T("Days"), Lang.T("Hours") };
            d.LineWeights = new[] { 4.0, 3.0, 1.2 };
            d.TotalLabel = Lang.T("Total hours"); d.TotalText = Dec(totSec / 3600);
        }
        return d;
    }

    // photo -> JPEG bytes (white background, max width), for PDF / Word
    public static (byte[] Data, int W, int H)? Jpeg(string path, int maxW = 1000)
    {
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(path); bi.EndInit();
            double sc = bi.PixelWidth > maxW ? (double)maxW / bi.PixelWidth : 1;
            int w = Math.Max(1, (int)(bi.PixelWidth * sc)), h = Math.Max(1, (int)(bi.PixelHeight * sc));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));
                dc.DrawImage(bi, new Rect(0, 0, w, h));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new JpegBitmapEncoder { QualityLevel = 85 };
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var ms = new MemoryStream(); enc.Save(ms);
            return (ms.ToArray(), w, h);
        }
        catch { return null; }
    }

    // ---------------- PDF ----------------
    public static void Pdf(string path, InvoiceData d)
    {
        var p = new Export.PdfDoc();
        p.Heading(d.Title, 26, "0.12 0.16 0.22", 6);
        var meta = new List<string>();
        if (d.Number.Length > 0) meta.Add(Lang.T("Invoice no.") + ": " + d.Number);
        meta.Add(Lang.T("Date") + ": " + d.Date);
        p.Paragraph(string.Join("      ", meta), 10, false, "0.42 0.45 0.5", 0);
        p.Paragraph(Lang.T("Period") + ": " + d.Period, 10, false, "0.42 0.45 0.5", 8);
        if (d.Opt.From.Trim().Length > 0 || d.Opt.To.Trim().Length > 0)
            p.TwoColumns(Lang.T("FROM"), d.Opt.From.Trim(), Lang.T("BILL TO"), d.Opt.To.Trim());
        p.Table(d.LineHeader, d.LineWeights, d.Lines);
        p.TotalRight(d.TotalLabel, d.TotalText);
        if (d.Opt.Note.Trim().Length > 0) { p.Down(8); p.Paragraph(d.Opt.Note.Trim(), 9.5, false, "0.3 0.33 0.38", 6); }

        p.Down(8);
        p.Heading(Lang.T("Work done"), 15, "0.18 0.31 0.62", 8);
        foreach (var w in d.Work)
        {
            p.Need(60);
            p.Paragraph(w.Title, 11.5, true, "0.12 0.16 0.22", 1);
            p.Paragraph(w.Days + "   ·   " + w.Hours + (d.Opt.Prices ? "   ·   " + w.Amount : ""), 8.5, false, "0.5 0.52 0.56", 3);
            if (w.Notes.Length > 0) p.Paragraph(w.Notes, 9.5, false, "0.15 0.18 0.22", 3);
            if (w.Links.Count > 0) p.Paragraph(Lang.T("Links") + ": " + string.Join("   ", w.Links), 8.5, false, "0.18 0.31 0.62", 3);
            var ids = new List<int>();
            foreach (var ph in w.Photos) { var j = Jpeg(ph); if (j != null) ids.Add(p.AddImage(j.Value.Data, j.Value.W, j.Value.H)); }
            if (ids.Count > 0) p.ImageGrid(ids);
            p.Down(8);
        }
        p.Save(path);
    }

    // ---------------- Word (.docx) ----------------
    static string X(string s) => SecurityElement.Escape(s ?? "") ?? "";

    static string Para(string text, int halfPts, bool bold, string color = "000000", int after = 80) =>
        $"<w:p><w:pPr><w:spacing w:after=\"{after}\"/></w:pPr><w:r><w:rPr>{(bold ? "<w:b/>" : "")}<w:color w:val=\"{color}\"/><w:sz w:val=\"{halfPts}\"/></w:rPr><w:t xml:space=\"preserve\">{X(text)}</w:t></w:r></w:p>";

    public static void Docx(string path, InvoiceData d)
    {
        const int total = 10466;
        var media = new List<(string Name, byte[] Data)>();
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\" xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:pic=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><w:body>");
        sb.Append(Para(d.Title, 52, true, "1F2937", 40));
        var meta = new List<string>();
        if (d.Number.Length > 0) meta.Add(Lang.T("Invoice no.") + ": " + d.Number);
        meta.Add(Lang.T("Date") + ": " + d.Date);
        sb.Append(Para(string.Join("      ", meta), 20, false, "6B7280", 20));
        sb.Append(Para(Lang.T("Period") + ": " + d.Period, 20, false, "6B7280", 160));

        string Cell(string text, int w, bool head, bool right = false, bool borders = true, bool bold = false) =>
            $"<w:tc><w:tcPr><w:tcW w:w=\"{w}\" w:type=\"dxa\"/>{(head ? "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"E8ECF5\"/>" : "")}</w:tcPr>" +
            string.Concat((text ?? "").Split('\n').Select(line => $"<w:p><w:pPr><w:spacing w:after=\"20\"/>{(right ? "<w:jc w:val=\"right\"/>" : "")}</w:pPr><w:r><w:rPr>{(head || bold ? "<w:b/>" : "")}<w:sz w:val=\"19\"/></w:rPr><w:t xml:space=\"preserve\">{X(line)}</w:t></w:r></w:p>")) + "</w:tc>";
        string TblStart(int[] widths, bool borders)
        {
            var t = new StringBuilder("<w:tbl><w:tblPr><w:tblW w:w=\"0\" w:type=\"auto\"/>");
            if (borders)
            {
                t.Append("<w:tblBorders>");
                foreach (var b in new[] { "top", "left", "bottom", "right", "insideH", "insideV" }) t.Append($"<w:{b} w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"C8CCD4\"/>");
                t.Append("</w:tblBorders>");
            }
            t.Append("<w:tblCellMar><w:left w:w=\"80\" w:type=\"dxa\"/><w:right w:w=\"80\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr><w:tblGrid>");
            foreach (var w in widths) t.Append($"<w:gridCol w:w=\"{w}\"/>");
            t.Append("</w:tblGrid>");
            return t.ToString();
        }

        if (d.Opt.From.Trim().Length > 0 || d.Opt.To.Trim().Length > 0)
        {
            var half = new[] { total / 2, total / 2 };
            sb.Append(TblStart(half, false));
            sb.Append("<w:tr>" + Cell(Lang.T("FROM") + "\n" + d.Opt.From.Trim(), half[0], false) + Cell(Lang.T("BILL TO") + "\n" + d.Opt.To.Trim(), half[1], false) + "</w:tr></w:tbl>");
            sb.Append(Para("", 10, false));
        }

        var cw = d.LineWeights.Select(x => (int)(total * x / d.LineWeights.Sum())).ToArray();
        sb.Append(TblStart(cw, true));
        sb.Append("<w:tr>" + string.Concat(d.LineHeader.Select((h, i) => Cell(h, cw[i], true))) + "</w:tr>");
        foreach (var r in d.Lines) sb.Append("<w:tr>" + string.Concat(cw.Select((w, i) => Cell(i < r.Length ? r[i] : "", w, false))) + "</w:tr>");
        sb.Append("</w:tbl>");
        var totalLine = d.TotalLabel + "   " + d.TotalText;
        sb.Append($"<w:p><w:pPr><w:spacing w:before=\"120\" w:after=\"120\"/><w:jc w:val=\"right\"/></w:pPr><w:r><w:rPr><w:b/><w:sz w:val=\"26\"/></w:rPr><w:t xml:space=\"preserve\">{X(totalLine)}</w:t></w:r></w:p>");
        if (d.Opt.Note.Trim().Length > 0) sb.Append(Para(d.Opt.Note.Trim(), 19, false, "4B5563", 120));

        sb.Append(Para(Lang.T("Work done"), 30, true, "2F4F9E", 100));
        int picId = 1;
        foreach (var w in d.Work)
        {
            sb.Append(Para(w.Title, 23, true, "1F2937", 20));
            sb.Append(Para(w.Days + "   ·   " + w.Hours + (d.Opt.Prices ? "   ·   " + w.Amount : ""), 17, false, "6B7280", 40));
            if (w.Notes.Length > 0) foreach (var line in w.Notes.Replace("\r", "").Split('\n')) sb.Append(Para(line, 19, false, "1F2937", 20));
            if (w.Links.Count > 0) sb.Append(Para(Lang.T("Links") + ": " + string.Join("   ", w.Links), 17, false, "2F4F9E", 40));
            var run = new StringBuilder();
            foreach (var ph in w.Photos)
            {
                var j = Jpeg(ph); if (j == null) continue;
                media.Add(($"image{picId}.jpg", j.Value.Data));
                double wEmu = Math.Min(3000000.0, j.Value.W * 9525.0), hEmu = wEmu * j.Value.H / j.Value.W;
                if (hEmu > 2300000) { hEmu = 2300000; wEmu = hEmu * j.Value.W / j.Value.H; }
                long cx = (long)wEmu, cy = (long)hEmu;
                run.Append($"<w:r><w:drawing><wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"90000\"><wp:extent cx=\"{cx}\" cy=\"{cy}\"/><wp:docPr id=\"{picId}\" name=\"Picture {picId}\"/><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic><pic:nvPicPr><pic:cNvPr id=\"{picId}\" name=\"image{picId}.jpg\"/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed=\"rIdImg{picId}\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill><pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{cx}\" cy=\"{cy}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr></pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r><w:r><w:t xml:space=\"preserve\"> </w:t></w:r>");
                picId++;
            }
            if (run.Length > 0) sb.Append($"<w:p><w:pPr><w:spacing w:after=\"160\"/></w:pPr>{run}</w:p>");
            else sb.Append(Para("", 8, false, "000000", 100));
        }
        sb.Append("<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"720\" w:right=\"720\" w:bottom=\"720\" w:left=\"720\" w:header=\"400\" w:footer=\"400\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>");

        if (File.Exists(path)) File.Delete(path);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        void AddText(string name, string content) { var e = zip.CreateEntry(name); using var s = new StreamWriter(e.Open(), new UTF8Encoding(false)); s.Write(content); }
        AddText("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Default Extension=\"jpg\" ContentType=\"image/jpeg\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
        AddText("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
        var rels = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
        for (int i = 0; i < media.Count; i++) rels.Append($"<Relationship Id=\"rIdImg{i + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"media/{media[i].Name}\"/>");
        rels.Append("</Relationships>");
        AddText("word/_rels/document.xml.rels", rels.ToString());
        AddText("word/document.xml", sb.ToString());
        foreach (var m in media) { var e = zip.CreateEntry("word/media/" + m.Name); using var st = e.Open(); st.Write(m.Data, 0, m.Data.Length); }
    }

    // ---------------- in-app document (preview and printing) ----------------
    public static FlowDocument Doc(InvoiceData d)
    {
        var blue = new SolidColorBrush(Color.FromRgb(0x2F, 0x4F, 0x9E)); var dim = new SolidColorBrush(Color.FromRgb(0x6B, 0x72, 0x80));
        var dark = new SolidColorBrush(Color.FromRgb(0x1F, 0x29, 0x37));
        var fd = new FlowDocument
        {
            FontFamily = new FontFamily("Segoe UI"), FontSize = 13, PagePadding = new Thickness(48), PageWidth = 794, ColumnWidth = 10000,
            Background = Brushes.White, Foreground = Brushes.Black
        };
        Paragraph P(string text, double size, bool bold, Brush fg, double after) =>
            new Paragraph(new Run(text) { FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = fg }) { Margin = new Thickness(0, 0, 0, after) };

        fd.Blocks.Add(P(d.Title, 30, true, dark, 4));
        var meta = new List<string>();
        if (d.Number.Length > 0) meta.Add(Lang.T("Invoice no.") + ": " + d.Number);
        meta.Add(Lang.T("Date") + ": " + d.Date);
        fd.Blocks.Add(P(string.Join("      ", meta), 12, false, dim, 0));
        fd.Blocks.Add(P(Lang.T("Period") + ": " + d.Period, 12, false, dim, 14));

        if (d.Opt.From.Trim().Length > 0 || d.Opt.To.Trim().Length > 0)
        {
            var t = new Table { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 14) };
            t.Columns.Add(new TableColumn()); t.Columns.Add(new TableColumn());
            var g = new TableRowGroup(); var r = new TableRow();
            TableCell C(string title, string body)
            {
                var c = new TableCell();
                c.Blocks.Add(P(title, 10, true, dim, 2)); c.Blocks.Add(P(body, 13, false, Brushes.Black, 0));
                return c;
            }
            r.Cells.Add(C(Lang.T("FROM"), d.Opt.From.Trim())); r.Cells.Add(C(Lang.T("BILL TO"), d.Opt.To.Trim()));
            g.Rows.Add(r); t.RowGroups.Add(g); fd.Blocks.Add(t);
        }

        var tb = new Table { CellSpacing = 0, BorderBrush = new SolidColorBrush(Color.FromRgb(0xC8, 0xCC, 0xD4)), BorderThickness = new Thickness(1) };
        foreach (var w in d.LineWeights) tb.Columns.Add(new TableColumn { Width = new GridLength(w, GridUnitType.Star) });
        var rg = new TableRowGroup(); tb.RowGroups.Add(rg);
        TableRow Row(string[] cells, bool head)
        {
            var row = new TableRow { Background = head ? new SolidColorBrush(Color.FromRgb(0xE8, 0xEC, 0xF5)) : null };
            for (int i = 0; i < d.LineWeights.Length; i++)
                row.Cells.Add(new TableCell(new Paragraph(new Run(i < cells.Length ? cells[i] : "") { FontSize = 12, FontWeight = head ? FontWeights.SemiBold : FontWeights.Normal }) { Margin = new Thickness(0) })
                { Padding = new Thickness(6, 4, 6, 4), BorderBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0xE3, 0xE8)), BorderThickness = new Thickness(0, 0, 0, 1) });
            return row;
        }
        rg.Rows.Add(Row(d.LineHeader, true));
        foreach (var l in d.Lines) rg.Rows.Add(Row(l, false));
        fd.Blocks.Add(tb);
        var tot = P(d.TotalLabel + "   " + d.TotalText, 17, true, dark, 10); tot.TextAlignment = TextAlignment.Right; tot.Margin = new Thickness(0, 10, 0, 10);
        fd.Blocks.Add(tot);
        if (d.Opt.Note.Trim().Length > 0) fd.Blocks.Add(P(d.Opt.Note.Trim(), 12, false, dim, 14));

        var wh = P(Lang.T("Work done"), 20, true, blue, 8); wh.Margin = new Thickness(0, 16, 0, 8); fd.Blocks.Add(wh);
        foreach (var w in d.Work)
        {
            var title = P(w.Title, 15, true, dark, 1); title.KeepWithNext = true; fd.Blocks.Add(title);
            fd.Blocks.Add(P(w.Days + "   ·   " + w.Hours + (d.Opt.Prices ? "   ·   " + w.Amount : ""), 11, false, dim, 4));
            if (w.Notes.Length > 0) fd.Blocks.Add(P(w.Notes, 12.5, false, Brushes.Black, 4));
            if (w.Links.Count > 0) fd.Blocks.Add(P(Lang.T("Links") + ": " + string.Join("   ", w.Links), 11, false, blue, 4));
            if (w.Photos.Count > 0)
            {
                var para = new Paragraph { Margin = new Thickness(0, 4, 0, 12) };
                foreach (var ph in w.Photos)
                {
                    try
                    {
                        var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 700; bi.UriSource = new Uri(ph); bi.EndInit();
                        para.Inlines.Add(new InlineUIContainer(new Image { Source = bi, Width = 330, Margin = new Thickness(0, 0, 10, 8), Stretch = Stretch.Uniform }));
                    }
                    catch { }
                }
                fd.Blocks.Add(para);
            }
        }
        return fd;
    }
}
