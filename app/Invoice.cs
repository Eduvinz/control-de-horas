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
    public List<ExtraItem> Extras = new();
}

public class WorkItem
{
    public string Title = "", Days = "", Hours = "", Amount = "", Notes = "";
    public List<string> Links = new();
    public List<string> Photos = new();
    public List<string[]> Sessions = new();   // date, start, duration, amount
}

public class InvoiceData
{
    public InvoiceOptions Opt;
    public string Title = "", Number = "", Date = "", Period = "", TotalLabel = "", TotalText = "", Note = "";
    public string[] LineHeader = Array.Empty<string>();
    public double[] LineWeights = Array.Empty<double>();
    public List<string[]> Lines = new();
    public List<WorkItem> Work = new();
}

// Invoice / full work report: tasks done, notes, links and photos. Built in memory, previewed in the app,
// and exported to PDF, Word (.docx) or printed. No Word is needed.
public static class Invoice
{
    // Optional translation map (original text -> translated text) set by the "Translate report" feature.
    public static Dictionary<string, string> Map;
    static string Tr(string s) => Map != null && s != null && Map.TryGetValue(s, out var t) ? t : Lang.T(s);
    static string Tr(string s, params object[] a) => string.Format(Tr(s), a);

    // Every fixed label of the document (English keys); translated together with the user's own texts.
    public static readonly string[] Labels = { "manual", "Description", "Hours", "Rate", "Amount", "Total", "Task", "Days", "Total hours", "Invoice no.", "Date", "Period", "FROM", "BILL TO", "Work done", "WHAT WAS DONE", "No description written.", "SESSIONS", "Start time", "Duration", "REFERENCE LINKS", "PHOTOS", "INVOICE", "WORK REPORT" };

    // Texts that need translating for a given document: the labels plus the user's own text.
    public static List<string> TextsToTranslate(InvoiceData d)
    {
        var l = new List<string>(Labels);
        foreach (var w in d.Work) { l.Add(w.Title); if (w.Notes.Length > 0) l.Add(w.Notes); }
        if (d.Opt.Note.Trim().Length > 0) l.Add(d.Opt.Note.Trim());
        foreach (var x in d.Opt.Extras) l.Add(x.Description);
        return l.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
    }

    static string Dec(double v) => v.ToString("0.00", Lang.Culture);

    public static InvoiceData Build(IEnumerable<Entry> rep, List<Todo> todos, string cur, string period, InvoiceOptions o)
    {
        var d = new InvoiceData
        {
            Opt = o,
            Title = Tr(o.Prices ? "INVOICE" : "WORK REPORT"),
            Number = o.Number,
            Date = DateTime.Today.ToString("yyyy-MM-dd"),
            Period = period,
            Note = Tr(o.Note.Trim())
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
                ? new[] { Tr(g.Key), Dec(hrs), hrs > 0 ? Fmt.Money(mon / hrs, cur) + "/h" : "", Fmt.Money(mon, cur) }
                : new[] { Tr(g.Key), days, Dec(hrs) });
            d.Work.Add(new WorkItem
            {
                Title = Tr(g.Key), Days = days, Hours = Fmt.Hm(sec), Amount = Fmt.Money(mon, cur),
                Sessions = g.OrderBy(x => x.Start).Select(x => new[] { x.Date, x.Manual ? Tr("manual") : x.Start.ToString("HH:mm"), Fmt.Hm(x.Seconds), Fmt.Money(x.Seconds / 3600 * x.Rate, cur) }).ToList(),
                Notes = o.Notes ? Tr((todo?.Notes ?? "").Trim()) : "",
                Links = o.Notes ? (todo?.Links.Where(l => !string.IsNullOrWhiteSpace(l)).ToList() ?? new List<string>()) : new List<string>(),
                Photos = o.Photos ? (todo?.Photos.Where(File.Exists).ToList() ?? new List<string>()) : new List<string>()
            });
        }
        var extraLines = new List<string[]>();
        if (o.Prices)
            foreach (var x in o.Extras.Where(x => !string.IsNullOrWhiteSpace(x.Description) || x.Amount != 0))
            {
                totMon += x.Amount;
                extraLines.Add(new[] { Tr(x.Description.Trim()), "", "", Fmt.Money(x.Amount, cur) });
            }
        if (o.Prices)
        {
            d.Lines.AddRange(extraLines);
            d.LineHeader = new[] { Tr("Description"), Tr("Hours"), Tr("Rate"), Tr("Amount") };
            d.LineWeights = new[] { 5.0, 1.2, 1.6, 1.8 };
            d.TotalLabel = Tr("Total"); d.TotalText = Fmt.Money(totMon, cur);
        }
        else
        {
            d.LineHeader = new[] { Tr("Task"), Tr("Days"), Tr("Hours") };
            d.LineWeights = new[] { 4.0, 3.0, 1.2 };
            d.TotalLabel = Tr("Total hours"); d.TotalText = Dec(totSec / 3600);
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
    // The built-in PDF font only covers Western European letters. For other scripts (Russian, Greek, Arabic, CJK, ...)
    // the pages are drawn from the same document used for the preview and stored as pictures.
    static bool NeedsUnicode(InvoiceData d)
    {
        var all = new StringBuilder();
        all.Append(d.Title).Append(d.Number).Append(d.Period).Append(d.TotalLabel).Append(d.Note).Append(d.Opt.From).Append(d.Opt.To);
        foreach (var h in d.LineHeader) all.Append(h);
        foreach (var r in d.Lines) foreach (var c in r) all.Append(c);
        foreach (var w in d.Work)
        {
            all.Append(w.Title).Append(w.Notes);
            foreach (var l in w.Links) all.Append(l);
            foreach (var r in w.Sessions) foreach (var c in r) all.Append(c);
        }
        foreach (var l in Labels) all.Append(Tr(l));
        return all.ToString().Any(ch => ch > 255 && ch != '→' && ch != '–' && ch != '—' && ch != '✓');
    }

    static void PdfRaster(string path, InvoiceData d)
    {
        const double PW = 794, PH = 1123, K = 2;   // A4 at 96 dpi, drawn at 2x
        var doc = Doc(d);
        doc.PageWidth = PW; doc.PageHeight = PH; doc.PagePadding = new Thickness(40); doc.ColumnWidth = 10000;
        var pag = ((IDocumentPaginatorSource)doc).DocumentPaginator;
        pag.ComputePageCount();
        var p = new Export.PdfDoc();
        for (int i = 0; i < pag.PageCount; i++)
        {
            using var page = pag.GetPage(i);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, PW, PH));
                dc.DrawRectangle(new VisualBrush(page.Visual), null, new Rect(0, 0, PW, PH));
            }
            var rtb = new RenderTargetBitmap((int)(PW * K), (int)(PH * K), 96 * K, 96 * K, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new JpegBitmapEncoder { QualityLevel = 88 };
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var ms = new MemoryStream(); enc.Save(ms);
            p.AddRasterPage(ms.ToArray(), (int)(PW * K), (int)(PH * K));
        }
        p.Save(path);
    }


    public static void Pdf(string path, InvoiceData d)
    {
        if (NeedsUnicode(d)) { PdfRaster(path, d); return; }
        var p = new Export.PdfDoc();
        p.Heading(d.Title, 26, "0.12 0.16 0.22", 6);
        var meta = new List<string>();
        if (d.Number.Length > 0) meta.Add(Tr("Invoice no.") + ": " + d.Number);
        meta.Add(Tr("Date") + ": " + d.Date);
        p.Paragraph(string.Join("      ", meta), 10, false, "0.42 0.45 0.5", 0);
        p.Paragraph(Tr("Period") + ": " + d.Period, 10, false, "0.42 0.45 0.5", 8);
        if (d.Opt.From.Trim().Length > 0 || d.Opt.To.Trim().Length > 0)
            p.TwoColumns(Tr("FROM"), d.Opt.From.Trim(), Tr("BILL TO"), d.Opt.To.Trim());
        p.Table(d.LineHeader, d.LineWeights, d.Lines);
        p.TotalRight(d.TotalLabel, d.TotalText);
        if (d.Note.Length > 0) { p.Down(8); p.Paragraph(d.Note, 9.5, false, "0.3 0.33 0.38", 6); }

        p.Down(8);
        p.Heading(Tr("Work done"), 15, "0.07 0.09 0.12", 8);
        int n = 0;
        foreach (var w in d.Work)
        {
            n++;
            p.Need(90);
            p.Band(n + ". " + w.Title, w.Hours + (d.Opt.Prices ? "   ·   " + w.Amount : ""));
            p.Paragraph(w.Days, 8.5, false, "0.5 0.52 0.56", 5);
            p.Paragraph(Tr("WHAT WAS DONE"), 7.5, true, "0.42 0.45 0.5", 1);
            p.Paragraph(w.Notes.Length > 0 ? w.Notes : Tr("No description written."), 10, false, w.Notes.Length > 0 ? "0.1 0.12 0.16" : "0.55 0.57 0.6", 6);
            if (w.Sessions.Count > 0)
            {
                p.Paragraph(Tr("SESSIONS"), 7.5, true, "0.42 0.45 0.5", 2);
                p.Table(d.Opt.Prices ? new[] { Tr("Date"), Tr("Start time"), Tr("Duration"), Tr("Amount") } : new[] { Tr("Date"), Tr("Start time"), Tr("Duration") },
                    d.Opt.Prices ? new[] { 2.0, 1.5, 1.5, 2.0 } : new[] { 2.0, 1.5, 1.5 },
                    w.Sessions.Select(x => d.Opt.Prices ? x : x.Take(3).ToArray()).ToList());
                p.Down(-6);
            }
            if (w.Links.Count > 0)
            {
                p.Paragraph(Tr("REFERENCE LINKS"), 7.5, true, "0.42 0.45 0.5", 1);
                foreach (var l in w.Links) p.Paragraph(l, 9, false, "0.2 0.22 0.27", 1);
                p.Down(5);
            }
            var ids = new List<int>();
            foreach (var ph in w.Photos) { var j = Jpeg(ph); if (j != null) ids.Add(p.AddImage(j.Value.Data, j.Value.W, j.Value.H)); }
            if (ids.Count > 0)
            {
                p.Paragraph(Tr("PHOTOS"), 7.5, true, "0.42 0.45 0.5", 3);
                p.ImageGrid(ids);
            }
            p.Rule();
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
        if (d.Number.Length > 0) meta.Add(Tr("Invoice no.") + ": " + d.Number);
        meta.Add(Tr("Date") + ": " + d.Date);
        sb.Append(Para(string.Join("      ", meta), 20, false, "6B7280", 20));
        sb.Append(Para(Tr("Period") + ": " + d.Period, 20, false, "6B7280", 160));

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
            sb.Append("<w:tr>" + Cell(Tr("FROM") + "\n" + d.Opt.From.Trim(), half[0], false) + Cell(Tr("BILL TO") + "\n" + d.Opt.To.Trim(), half[1], false) + "</w:tr></w:tbl>");
            sb.Append(Para("", 10, false));
        }

        var cw = d.LineWeights.Select(x => (int)(total * x / d.LineWeights.Sum())).ToArray();
        sb.Append(TblStart(cw, true));
        sb.Append("<w:tr>" + string.Concat(d.LineHeader.Select((h, i) => Cell(h, cw[i], true))) + "</w:tr>");
        foreach (var r in d.Lines) sb.Append("<w:tr>" + string.Concat(cw.Select((w, i) => Cell(i < r.Length ? r[i] : "", w, false))) + "</w:tr>");
        sb.Append("</w:tbl>");
        var totalLine = d.TotalLabel + "   " + d.TotalText;
        sb.Append($"<w:p><w:pPr><w:spacing w:before=\"120\" w:after=\"120\"/><w:jc w:val=\"right\"/></w:pPr><w:r><w:rPr><w:b/><w:sz w:val=\"26\"/></w:rPr><w:t xml:space=\"preserve\">{X(totalLine)}</w:t></w:r></w:p>");
        if (d.Note.Length > 0) sb.Append(Para(d.Note, 19, false, "4B5563", 120));

        sb.Append(Para(Tr("Work done"), 30, true, "111827", 100));
        int picId = 1, num = 0;
        string Label(string t) => Para(t, 15, true, "6B7280", 20);
        foreach (var w in d.Work)
        {
            num++;
            // shaded title band
            var titleTxt = num + ". " + w.Title;
            var metaTxt = w.Hours + (d.Opt.Prices ? "   ·   " + w.Amount : "");
            sb.Append(TblStart(new[] { total }, false));
            sb.Append($"<w:tr><w:tc><w:tcPr><w:tcW w:w=\"{total}\" w:type=\"dxa\"/><w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"E5E8EE\"/><w:tcBorders><w:left w:val=\"single\" w:sz=\"24\" w:space=\"0\" w:color=\"1F2937\"/></w:tcBorders></w:tcPr>");
            sb.Append($"<w:p><w:pPr><w:spacing w:before=\"40\" w:after=\"0\"/></w:pPr><w:r><w:rPr><w:b/><w:sz w:val=\"25\"/></w:rPr><w:t xml:space=\"preserve\">{X(titleTxt)}</w:t></w:r></w:p>");
            sb.Append($"<w:p><w:pPr><w:spacing w:after=\"40\"/></w:pPr><w:r><w:rPr><w:color w:val=\"4B5563\"/><w:sz w:val=\"18\"/></w:rPr><w:t xml:space=\"preserve\">{X(metaTxt)}</w:t></w:r></w:p></w:tc></w:tr></w:tbl>");
            sb.Append(Para(w.Days, 17, false, "6B7280", 60));
            sb.Append(Label(Tr("WHAT WAS DONE")));
            if (w.Notes.Length > 0) foreach (var line in w.Notes.Replace("\r", "").Split('\n')) sb.Append(Para(line, 19, false, "1F2937", 20));
            else sb.Append(Para(Tr("No description written."), 19, false, "9CA3AF", 20));
            if (w.Sessions.Count > 0)
            {
                sb.Append(Label(Tr("SESSIONS")));
                var hdr = d.Opt.Prices ? new[] { Tr("Date"), Tr("Start time"), Tr("Duration"), Tr("Amount") } : new[] { Tr("Date"), Tr("Start time"), Tr("Duration") };
                var sw = hdr.Select(_ => total / hdr.Length).ToArray();
                sb.Append(TblStart(sw, true));
                sb.Append("<w:tr>" + string.Concat(hdr.Select((h, i) => Cell(h, sw[i], true))) + "</w:tr>");
                foreach (var r in w.Sessions) sb.Append("<w:tr>" + string.Concat(sw.Select((x, i) => Cell(r[i], x, false))) + "</w:tr>");
                sb.Append("</w:tbl>");
                sb.Append(Para("", 8, false, "000000", 40));
            }
            if (w.Links.Count > 0)
            {
                sb.Append(Label(Tr("REFERENCE LINKS")));
                foreach (var l in w.Links) sb.Append(Para(l, 17, false, "374151", 20));
            }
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
            if (run.Length > 0) { sb.Append(Label(Tr("PHOTOS"))); sb.Append($"<w:p><w:pPr><w:spacing w:after=\"120\"/></w:pPr>{run}</w:p>"); }
            sb.Append($"<w:p><w:pPr><w:pBdr><w:bottom w:val=\"single\" w:sz=\"4\" w:space=\"1\" w:color=\"C8CCD4\"/></w:pBdr><w:spacing w:after=\"200\"/></w:pPr></w:p>");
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
        if (d.Number.Length > 0) meta.Add(Tr("Invoice no.") + ": " + d.Number);
        meta.Add(Tr("Date") + ": " + d.Date);
        fd.Blocks.Add(P(string.Join("      ", meta), 12, false, dim, 0));
        fd.Blocks.Add(P(Tr("Period") + ": " + d.Period, 12, false, dim, 14));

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
            r.Cells.Add(C(Tr("FROM"), d.Opt.From.Trim())); r.Cells.Add(C(Tr("BILL TO"), d.Opt.To.Trim()));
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
        if (d.Note.Length > 0) fd.Blocks.Add(P(d.Note, 12, false, dim, 14));

        var wh = P(Tr("Work done"), 22, true, dark, 8); wh.Margin = new Thickness(0, 18, 0, 10); fd.Blocks.Add(wh);
        var border = new SolidColorBrush(Color.FromRgb(0xB8, 0xBD, 0xC7)); var band = new SolidColorBrush(Color.FromRgb(0xE5, 0xE8, 0xEE));
        var label = new SolidColorBrush(Color.FromRgb(0x6B, 0x72, 0x80));
        Paragraph Lbl(string t) => new Paragraph(new Run(t) { FontSize = 10, FontWeight = FontWeights.Bold, Foreground = label }) { Margin = new Thickness(12, 10, 12, 3) };
        Paragraph Txt(string t, double size, Brush fg) => new Paragraph(new Run(t) { FontSize = size, Foreground = fg }) { Margin = new Thickness(12, 0, 12, 2) };
        int num = 0;
        foreach (var w in d.Work)
        {
            num++;
            var sec = new Section { Margin = new Thickness(0, 0, 0, 18), BorderBrush = border, BorderThickness = new Thickness(1) };
            var head = new Paragraph { Background = band, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0), BorderBrush = dark, BorderThickness = new Thickness(4, 0, 0, 0), KeepWithNext = true };
            head.Inlines.Add(new Run(num + ". " + w.Title) { FontSize = 16, FontWeight = FontWeights.Bold, Foreground = dark });
            head.Inlines.Add(new Run("     " + w.Hours + (d.Opt.Prices ? "   ·   " + w.Amount : "")) { FontSize = 12, Foreground = dim });
            sec.Blocks.Add(head);
            var days = Txt(w.Days, 11, dim); days.Margin = new Thickness(12, 6, 12, 0); sec.Blocks.Add(days);

            sec.Blocks.Add(Lbl(Tr("WHAT WAS DONE")));
            sec.Blocks.Add(w.Notes.Length > 0 ? Txt(w.Notes, 13, Brushes.Black) : Txt(Tr("No description written."), 12, new SolidColorBrush(Color.FromRgb(0x9C, 0xA3, 0xAF))));

            if (w.Sessions.Count > 0)
            {
                sec.Blocks.Add(Lbl(Tr("SESSIONS")));
                var hdr = d.Opt.Prices ? new[] { Tr("Date"), Tr("Start time"), Tr("Duration"), Tr("Amount") } : new[] { Tr("Date"), Tr("Start time"), Tr("Duration") };
                var st = new Table { CellSpacing = 0, Margin = new Thickness(12, 0, 12, 4) };
                foreach (var _ in hdr) st.Columns.Add(new TableColumn());
                var grp = new TableRowGroup(); st.RowGroups.Add(grp);
                TableRow SRow(string[] cells, bool h)
                {
                    var row = new TableRow { Background = h ? new SolidColorBrush(Color.FromRgb(0xF1, 0xF3, 0xF7)) : null };
                    for (int i = 0; i < hdr.Length; i++)
                        row.Cells.Add(new TableCell(new Paragraph(new Run(cells[i]) { FontSize = 11.5, FontWeight = h ? FontWeights.SemiBold : FontWeights.Normal }) { Margin = new Thickness(0) })
                        { Padding = new Thickness(6, 3, 6, 3), BorderBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0xE3, 0xE8)), BorderThickness = new Thickness(0, 0, 0, 1) });
                    return row;
                }
                grp.Rows.Add(SRow(hdr, true));
                foreach (var r in w.Sessions) grp.Rows.Add(SRow(r, false));
                sec.Blocks.Add(st);
            }

            if (w.Links.Count > 0)
            {
                sec.Blocks.Add(Lbl(Tr("REFERENCE LINKS")));
                foreach (var l in w.Links) sec.Blocks.Add(Txt(l, 11.5, new SolidColorBrush(Color.FromRgb(0x37, 0x41, 0x51))));
            }

            if (w.Photos.Count > 0)
            {
                sec.Blocks.Add(Lbl(Tr("PHOTOS")));
                var para = new Paragraph { Margin = new Thickness(12, 2, 12, 12) };
                foreach (var ph in w.Photos)
                {
                    try
                    {
                        var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 700; bi.UriSource = new Uri(ph); bi.EndInit();
                        para.Inlines.Add(new InlineUIContainer(new Border { BorderBrush = border, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 10, 8), Child = new Image { Source = bi, Width = 320, Stretch = Stretch.Uniform } }));
                    }
                    catch { }
                }
                sec.Blocks.Add(para);
            }
            else sec.Blocks.Add(new Paragraph { Margin = new Thickness(0, 0, 0, 6) });
            fd.Blocks.Add(sec);
        }
        return fd;
    }
}
