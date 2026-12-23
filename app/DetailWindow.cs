using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ControlDeHoras;

// Task details: several links, notes / report and several photos
public class DetailWindow : Window
{
    readonly Todo todo; readonly string photoDir; readonly Action save;
    readonly TextBox notesBox; readonly WrapPanel wrap = new(); readonly StackPanel linksPanel = new();

    static readonly string[] ImgExt = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp" };
    static readonly Brush Field = new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x2C));
    static readonly Brush Line = new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x3A));
    static readonly Brush Dim = new SolidColorBrush(Color.FromRgb(0x8E, 0x8E, 0x9A));

    const string BtnTemplate = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
        <Grid>
          <Border Background='{TemplateBinding Background}' CornerRadius='8'/>
          <Border x:Name='hov' Background='#16FFFFFF' CornerRadius='8' Visibility='Hidden'/>
          <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hov' Property='Visibility' Value='Visible'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>";

    public DetailWindow(Todo t, string photoDir, Action save)
    {
        todo = t; this.photoDir = photoDir; this.save = save;
        Directory.CreateDirectory(photoDir);
        if (!string.IsNullOrWhiteSpace(t.Link) && !t.Links.Contains(t.Link)) t.Links.Insert(0, t.Link);
        t.Link = "";
        Title = Lang.T("Task details"); Width = 660; Height = 700; MinWidth = 500; MinHeight = 520;
        Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1F));
        Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF7));
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13;
        Topmost = true; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        AllowDrop = true;

        var root = new DockPanel { Margin = new Thickness(16) };

        var head = new TextBlock { Text = t.Text, FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);

        // footer: buttons
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        var add = Btn(Lang.T("Add photos...")); add.Click += (s, e) => AddFiles();
        var paste = Btn(Lang.T("Paste image")); paste.Click += (s, e) => PasteImage();
        var close = Btn(Lang.T("Close"), "#2F4F9E"); close.Click += (s, e) => Close();
        bar.Children.Add(add); bar.Children.Add(paste); bar.Children.Add(close);
        DockPanel.SetDock(bar, Dock.Bottom); root.Children.Add(bar);

        // photos
        var photosBox = new Border { Height = 150, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 4, 0, 0),
            Child = new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
        DockPanel.SetDock(photosBox, Dock.Bottom); root.Children.Add(photosBox);
        var photosLbl = Label(Lang.T("Photos (several: Add photos, Ctrl+V or drag images here)")); photosLbl.Margin = new Thickness(2, 10, 0, 0);
        DockPanel.SetDock(photosLbl, Dock.Bottom); root.Children.Add(photosLbl);

        // links (several)
        var linkHead = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var addLink = Btn(Lang.T("+ Add link")); addLink.Margin = new Thickness(0); addLink.Padding = new Thickness(10, 3, 10, 3);
        DockPanel.SetDock(addLink, Dock.Right); addLink.Click += (s, e) => { todo.Links.Add(""); FillLinks(true); };
        linkHead.Children.Add(addLink); linkHead.Children.Add(Label(Lang.T("Links")));
        DockPanel.SetDock(linkHead, Dock.Top); root.Children.Add(linkHead);
        var linksScroll = new ScrollViewer { Content = linksPanel, MaxHeight = 150, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(linksScroll, Dock.Top); root.Children.Add(linksScroll);

        // notes / report (fills the rest)
        var notesLbl = Label(Lang.T("Notes / report"));
        DockPanel.SetDock(notesLbl, Dock.Top); root.Children.Add(notesLbl);
        notesBox = Input(t.Notes ?? "");
        notesBox.AcceptsReturn = true; notesBox.AcceptsTab = true; notesBox.TextWrapping = TextWrapping.Wrap;
        notesBox.VerticalContentAlignment = VerticalAlignment.Top; notesBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        notesBox.Padding = new Thickness(10); notesBox.MinHeight = 100;
        notesBox.TextChanged += (s, e) => todo.Notes = notesBox.Text;   // reports see what is typed right away
        notesBox.LostFocus += (s, e) => save();
        root.Children.Add(notesBox);

        Content = root;

        // paste an image with Ctrl+V and drag files in
        PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && Clipboard.ContainsImage() && !Clipboard.ContainsText()) { PasteImage(); e.Handled = true; }
        };
        DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += (s, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files) AddPaths(files.Where(f => ImgExt.Contains(Path.GetExtension(f).ToLowerInvariant())));
        };

        Closing += (s, e) => { Commit(); };
        Loaded += (s, e) => notesBox.Focus();
        FillLinks(false);
        Fill();
    }

    void Commit()
    {
        todo.Notes = notesBox.Text;
        todo.Links = todo.Links.Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        save();
    }

    TextBlock Label(string text) => new TextBlock { Text = text, Foreground = Dim, FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 0, 0, 4), VerticalAlignment = VerticalAlignment.Center };

    TextBox Input(string text) => new TextBox
    {
        Text = text, Padding = new Thickness(8, 6, 8, 6), Background = Field, Foreground = Foreground, CaretBrush = Foreground,
        BorderBrush = Line, SelectionBrush = new SolidColorBrush(Color.FromRgb(0x5B, 0x8C, 0xFF))
    };

    Button Btn(string text, string bg = "#2A2A33") => new Button
    {
        Content = text, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(14, 7, 14, 7), Cursor = Cursors.Hand,
        Foreground = Brushes.White, Background = (Brush)new BrushConverter().ConvertFromString(bg), BorderThickness = new Thickness(0),
        Template = (ControlTemplate)XamlReader.Parse(BtnTemplate)
    };

    // ---------- links ----------
    void FillLinks(bool focusLast)
    {
        linksPanel.Children.Clear();
        if (todo.Links.Count == 0) todo.Links.Add("");
        TextBox last = null;
        for (int i = 0; i < todo.Links.Count; i++)
        {
            int idx = i;
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var del = Btn("✕"); del.Margin = new Thickness(6, 0, 0, 0); del.Padding = new Thickness(10, 5, 10, 5); DockPanel.SetDock(del, Dock.Right);
            del.Click += (s, e) => { if (idx < todo.Links.Count) todo.Links.RemoveAt(idx); save(); FillLinks(false); };
            var open = Btn(Lang.T("Open")); open.Margin = new Thickness(6, 0, 0, 0); DockPanel.SetDock(open, Dock.Right);
            var box = Input(todo.Links[i]);
            box.TextChanged += (s, e) => { if (idx < todo.Links.Count) todo.Links[idx] = box.Text; };
            box.LostFocus += (s, e) => save();
            open.Click += (s, e) => OpenLink(box.Text);
            row.Children.Add(del); row.Children.Add(open); row.Children.Add(box);
            linksPanel.Children.Add(row);
            last = box;
        }
        if (focusLast && last != null) last.Dispatcher.BeginInvoke(new Action(() => last.Focus()));
    }

    static void OpenLink(string text)
    {
        var l = (text ?? "").Trim(); if (l.Length == 0) return;
        if (!l.Contains("://")) l = "https://" + l;
        if (!Uri.TryCreate(l, UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https")) { MessageBox.Show(Lang.T("Only http or https links can be opened.")); return; }
        Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
    }

    // ---------- photos ----------
    void AddFiles()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = Lang.T("Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp") };
        if (dlg.ShowDialog() == true) AddPaths(dlg.FileNames);
    }

    void AddPaths(System.Collections.Generic.IEnumerable<string> files)
    {
        foreach (var f in files)
        {
            var dest = Path.Combine(photoDir, Guid.NewGuid().ToString("N") + Path.GetExtension(f));
            try { File.Copy(f, dest); todo.Photos.Add(dest); }
            catch (Exception ex) { MessageBox.Show(Lang.T("Could not add the photo:\n{0}", ex.Message)); }
        }
        save(); Fill();
    }

    void PasteImage()
    {
        if (!Clipboard.ContainsImage()) { MessageBox.Show(Lang.T("There is no image on the clipboard.")); return; }
        var img = Clipboard.GetImage();
        var dest = Path.Combine(photoDir, Guid.NewGuid().ToString("N") + ".png");
        using (var fs = File.Create(dest)) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(img)); enc.Save(fs); }
        todo.Photos.Add(dest); save(); Fill();
    }

    void Fill()
    {
        wrap.Children.Clear();
        foreach (var p in todo.Photos.ToList())
        {
            if (!File.Exists(p)) continue;
            var bi = new BitmapImage();
            try { bi.BeginInit(); bi.UriSource = new Uri(p); bi.DecodePixelWidth = 200; bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); }
            catch { continue; }   // a damaged picture must not break the window
            var img = new Image { Source = bi, Width = 150, Height = 110, Stretch = Stretch.UniformToFill, Cursor = Cursors.Hand, ToolTip = Lang.T("Click: open. Right-click: remove") };
            var path = p;
            img.MouseLeftButtonUp += (s, e) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            img.MouseRightButtonUp += (s, e) =>
            {
                if (MessageBox.Show(Lang.T("Remove this photo from the task?"), Lang.T("Remove"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                todo.Photos.Remove(path); try { File.Delete(path); } catch { } save(); Fill();
            };
            wrap.Children.Add(new Border { Child = img, Margin = new Thickness(4), CornerRadius = new CornerRadius(6), ClipToBounds = true });
        }
        if (wrap.Children.Count == 0) wrap.Children.Add(new TextBlock { Text = Lang.T("No photos yet."), Foreground = Dim, Margin = new Thickness(8) });
    }
}
