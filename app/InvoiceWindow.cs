using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace ControlDeHoras;

// Invoice / full report builder: fill in the details, see the document with tasks and photos right away,
// then save it as PDF or Word, or print it. No Word needed.
public class InvoiceWindow : Window
{
    readonly Store s; readonly Action save; readonly Func<InvoiceOptions, InvoiceData> build;
    readonly TextBox from, to, number, note;
    readonly CheckBox prices, photos, notes;
    readonly TextBox langBox = new() { Text = "en" };
    readonly TextBlock transStatus = new() { Foreground = Dim, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 4, 0, 0) };
    Button transBtn, origBtn;
    bool confirmedSend;
    readonly StackPanel extrasPanel = new();
    List<ExtraItem> extras = new();
    readonly FlowDocumentScrollViewer viewer = new();
    readonly DispatcherTimer debounce = new() { Interval = TimeSpan.FromMilliseconds(600) };

    const string BtnTemplate = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
        <Grid><Border Background='{TemplateBinding Background}' CornerRadius='8'/>
        <Border x:Name='hov' Background='#16FFFFFF' CornerRadius='8' Visibility='Hidden'/>
        <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hov' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers>
      </ControlTemplate>";

    static readonly Brush Field = new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x2C));
    static readonly Brush Line = new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x3A));
    static readonly Brush Dim = new SolidColorBrush(Color.FromRgb(0x8E, 0x8E, 0x9A));

    public InvoiceWindow(Store s, Action save, Func<InvoiceOptions, InvoiceData> build)
    {
        this.s = s; this.save = save; this.build = build;
        extras = s.InvoiceExtras.Select(x => new ExtraItem { Description = x.Description, Amount = x.Amount }).ToList();
        Title = Lang.T("Invoice / full report"); Width = 1240; Height = 820; MinWidth = 900; MinHeight = 600;
        Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1F));
        Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF7));
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; Topmost = true;

        var root = new DockPanel();
        var left = new StackPanel { Width = 330, Margin = new Thickness(16) };
        var leftScroll = new ScrollViewer { Content = left, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(leftScroll, Dock.Left);

        from = Multi(s.InvoiceFrom, 3); to = Multi(s.InvoiceTo, 3);
        number = new TextBox { Text = "INV-" + DateTime.Today.ToString("yyyyMMdd") }; Skin(number);
        note = Multi(s.InvoiceNote, 3);
        prices = Check(Lang.T("Include prices (invoice)"), s.InvoicePrices);
        photos = Check(Lang.T("Include photos"), s.InvoicePhotos);
        notes = Check(Lang.T("Include notes and links"), s.InvoiceNotes);

        left.Children.Add(Lbl(Lang.T("FROM (your name or company)"))); left.Children.Add(from);
        left.Children.Add(Lbl(Lang.T("BILL TO (client)"))); left.Children.Add(to);
        left.Children.Add(Lbl(Lang.T("INVOICE NUMBER"))); left.Children.Add(number);
        left.Children.Add(Lbl(Lang.T("PAYMENT INFO OR NOTES"))); left.Children.Add(note);
        var opts = new StackPanel { Margin = new Thickness(0, 12, 0, 12) };
        opts.Children.Add(prices); opts.Children.Add(photos); opts.Children.Add(notes);
        left.Children.Add(opts);
        left.Children.Add(Lbl(Lang.T("The period and the tasks come from the dates chosen in the Report tab.")));

        // ----- extra amounts added to the total (e.g. monthly support) -----
        left.Children.Add(Lbl(Lang.T("EXTRA AMOUNTS (added to the total)")));
        left.Children.Add(extrasPanel);
        var addAmt = Btn(Lang.T("+ Add amount")); addAmt.Margin = new Thickness(0, 0, 0, 10);
        addAmt.Click += (a, b) => { extras.Add(new ExtraItem()); FillExtras(); Refresh(); };
        left.Children.Add(addAmt);
        FillExtras();


        // ----- translate the whole report into any language -----
        left.Children.Add(Lbl(Lang.T("TRANSLATE REPORT")));
        Skin(langBox); langBox.Margin = new Thickness(0, 0, 0, 6); langBox.ToolTip = Lang.T("Language code, for example en, es, pt, fr, de, it, ja, zh-CN");
        var langRow = new DockPanel();
        var pick = Btn("\u25BE"); pick.Margin = new Thickness(6, 0, 0, 6); pick.Padding = new Thickness(10, 6, 10, 6); DockPanel.SetDock(pick, Dock.Right);
        pick.ToolTip = Lang.T("Pick a language"); pick.Click += (a, b) => PickLanguage(pick);
        langRow.Children.Add(pick); langRow.Children.Add(langBox);
        left.Children.Add(langRow);
        var transBar = new WrapPanel();
        transBtn = Btn(Lang.T("Translate"), "#2F4F9E"); transBtn.Click += async (a, b) => await DoTranslate();
        origBtn = Btn(Lang.T("Original")); origBtn.Click += (a, b) => { Invoice.Map = null; transStatus.Text = ""; Refresh(); };
        transBar.Children.Add(transBtn); transBar.Children.Add(origBtn);
        left.Children.Add(transBar); left.Children.Add(transStatus);

        var pdf = Btn(Lang.T("Save PDF"), "#2F4F9E"); pdf.Click += (a, b) => SaveFile("pdf");
        var word = Btn(Lang.T("Save Word")); word.Click += (a, b) => SaveFile("docx");
        var print = Btn(Lang.T("Print")); print.Click += (a, b) => Print();
        var close = Btn(Lang.T("Close")); close.Click += (a, b) => Close();
        var bar = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        bar.Children.Add(pdf); bar.Children.Add(word); bar.Children.Add(print); bar.Children.Add(close);
        left.Children.Add(bar);

        viewer.Margin = new Thickness(0, 12, 16, 12); viewer.Zoom = 85; viewer.IsToolBarVisible = false;
        viewer.Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x42));
        root.Children.Add(leftScroll); root.Children.Add(viewer);
        Content = root;

        debounce.Tick += (a, b) => { debounce.Stop(); Refresh(); };
        foreach (var t in new[] { from, to, number, note }) t.TextChanged += (a, b) => { debounce.Stop(); debounce.Start(); };
        foreach (var c in new[] { prices, photos, notes }) c.Click += (a, b) => Refresh();
        Closing += (a, b) => { Persist(); Invoice.Map = null; };
        Loaded += (a, b) => Refresh();
    }

    InvoiceOptions Opts() => new()
    {
        From = from.Text, To = to.Text, Number = number.Text.Trim(), Note = note.Text,
        Prices = prices.IsChecked == true, Photos = photos.IsChecked == true, Notes = notes.IsChecked == true,
        Extras = extras.Where(x => !string.IsNullOrWhiteSpace(x.Description) || x.Amount != 0).ToList()
    };

    void Persist()
    {
        s.InvoiceFrom = from.Text; s.InvoiceTo = to.Text; s.InvoiceNote = note.Text;
        s.InvoiceExtras = extras.Select(x => new ExtraItem { Description = x.Description, Amount = x.Amount }).ToList();
        s.InvoicePrices = prices.IsChecked == true; s.InvoicePhotos = photos.IsChecked == true; s.InvoiceNotes = notes.IsChecked == true;
        save();
    }

    void FillExtras()
    {
        extrasPanel.Children.Clear();
        foreach (var x in extras.ToList())
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var del = Btn("\u2715"); del.Margin = new Thickness(6, 0, 0, 0); del.Padding = new Thickness(10, 6, 10, 6); DockPanel.SetDock(del, Dock.Right);
            del.Click += (a, b) => { extras.Remove(x); FillExtras(); Refresh(); };
            var amt = new TextBox { Text = x.Amount == 0 ? "" : x.Amount.ToString("0.##", Lang.Culture), Width = 95 };
            Skin(amt); amt.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(amt, Dock.Right);
            amt.ToolTip = Lang.T("Amount");
            amt.TextChanged += (a, b) =>
            {
                if (amt.Text.Trim().Length == 0) x.Amount = 0;
                else if (Fmt.Num(amt.Text, out double v) && v >= 0) x.Amount = v;
                debounce.Stop(); debounce.Start();
            };
            var desc = new TextBox(); Skin(desc); desc.Margin = new Thickness(0);
            desc.Text = x.Description; desc.ToolTip = Lang.T("Description");
            desc.TextChanged += (a, b) => { x.Description = desc.Text; debounce.Stop(); debounce.Start(); };
            row.Children.Add(del); row.Children.Add(amt); row.Children.Add(desc);
            extrasPanel.Children.Add(row);
        }
    }

    void Refresh()
    {
        try { viewer.Document = Invoice.Doc(build(Opts())); }
        catch (Exception ex) { MessageBox.Show(ex.Message); }
    }

    void SaveFile(string ext)
    {
        Persist();
        var data = build(Opts());
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = ext == "pdf" ? Lang.T("PDF|*.pdf") : Lang.T("Word (document)|*.docx"),
            FileName = (Opts().Prices ? "invoice" : "work-report") + "-" + DateTime.Today.ToString("yyyy-MM-dd") + "." + ext
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            if (ext == "pdf") Invoice.Pdf(dlg.FileName, data); else Invoice.Docx(dlg.FileName, data);
            try { Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); } catch { }
        }
        catch (Exception ex) { MessageBox.Show(Lang.T("Could not save the file:\n{0}", ex.Message)); }
    }

    void Print()
    {
        var pd = new System.Windows.Controls.PrintDialog();
        if (pd.ShowDialog() != true) return;
        var doc = Invoice.Doc(build(Opts()));
        doc.PageHeight = pd.PrintableAreaHeight; doc.PageWidth = pd.PrintableAreaWidth; doc.PagePadding = new Thickness(40); doc.ColumnWidth = 10000;
        pd.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, Lang.T("Invoice / full report"));
    }


    // ---------- translation ----------
    static readonly (string Name, string Code)[] Languages =
    {
        ("English", "en"), ("Español", "es"), ("Português", "pt"), ("Français", "fr"), ("Deutsch", "de"), ("Italiano", "it"),
        ("Nederlands", "nl"), ("Polski", "pl"), ("Türkçe", "tr"), ("Русский", "ru"), ("العربية", "ar"), ("हिन्दी", "hi"),
        ("中文 (简体)", "zh-CN"), ("日本語", "ja"), ("한국어", "ko"), ("Svenska", "sv"), ("Ελληνικά", "el")
    };

    void PickLanguage(FrameworkElement anchor)
    {
        var menu = new ContextMenu();
        foreach (var (name, code) in Languages)
        {
            var c = code; var mi = new MenuItem { Header = name + "  (" + code + ")" };
            mi.Click += (a, b) => langBox.Text = c;
            menu.Items.Add(mi);
        }
        menu.PlacementTarget = anchor; menu.IsOpen = true;
    }

    async System.Threading.Tasks.Task DoTranslate()
    {
        var code = langBox.Text.Trim();
        if (code.Length == 0) return;
        if (!confirmedSend)
        {
            var ask = MessageBox.Show(Lang.T("To translate, the text of this report (task names and notes) is sent to the Google Translate online service. Continue?"),
                Lang.T("TRANSLATE REPORT"), MessageBoxButton.YesNo);
            if (ask != MessageBoxResult.Yes) return;
            confirmedSend = true;
        }
        transBtn.IsEnabled = false; origBtn.IsEnabled = false;
        transStatus.Text = Lang.T("Translating...");
        try
        {
            Invoice.Map = null;
            var raw = build(Opts());
            var texts = Invoice.TextsToTranslate(raw);
            var map = await Translator.TranslateManyAsync(texts, code, new Progress<int>(p => transStatus.Text = Lang.T("Translating...") + " " + p + "%"));
            Invoice.Map = map;
            transStatus.Text = Lang.T("Translated to {0}", code);
        }
        catch
        {
            Invoice.Map = null;
            transStatus.Text = Lang.T("Translation failed. Check your internet connection.");
        }
        finally { transBtn.IsEnabled = true; origBtn.IsEnabled = true; }
        Refresh();
    }

    // ---------- small UI helpers ----------
    void Skin(TextBox t)
    {
        t.Padding = new Thickness(8, 6, 8, 6); t.Background = Field; t.Foreground = Foreground; t.CaretBrush = Foreground; t.BorderBrush = Line;
        t.SelectionBrush = new SolidColorBrush(Color.FromRgb(0x5B, 0x8C, 0xFF)); t.Margin = new Thickness(0, 0, 0, 10);
    }

    TextBox Multi(string text, int lines)
    {
        var t = new TextBox { Text = text ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinLines = lines, MaxLines = lines + 2, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Skin(t); return t;
    }

    CheckBox Check(string text, bool on) => new() { Content = text, IsChecked = on, Foreground = Foreground, Margin = new Thickness(0, 3, 0, 3) };

    TextBlock Lbl(string text) => new() { Text = text, Foreground = Dim, FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 0, 0, 4), TextWrapping = TextWrapping.Wrap };

    Button Btn(string text, string bg = "#2A2A33") => new()
    {
        Content = text, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(14, 7, 14, 7), Cursor = System.Windows.Input.Cursors.Hand,
        Foreground = Brushes.White, Background = (Brush)new BrushConverter().ConvertFromString(bg), BorderThickness = new Thickness(0),
        Template = (ControlTemplate)XamlReader.Parse(BtnTemplate)
    };
}
