using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ControlDeHoras;

// Detalle de una tarea: link y fotos
public class DetailWindow : Window
{
    readonly Todo todo; readonly string photoDir; readonly Action save;
    readonly TextBox linkBox; readonly WrapPanel wrap = new();

    public DetailWindow(Todo t, string photoDir, Action save)
    {
        todo = t; this.photoDir = photoDir; this.save = save;
        Directory.CreateDirectory(photoDir);
        Title = "Detalle de tarea"; Width = 560; Height = 480;
        Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1F));
        Foreground = new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xF2));
        FontFamily = new FontFamily("Segoe UI"); FontSize = 13;
        Topmost = true; WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var root = new DockPanel { Margin = new Thickness(12) };
        var head = new TextBlock { Text = t.Text, FontSize = 18, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);

        var linkRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var open = Btn("Abrir"); open.Click += (s, e) => OpenLink();
        DockPanel.SetDock(open, Dock.Right);
        var lbl = new TextBlock { Text = "Link:", Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(lbl, Dock.Left);
        linkBox = new TextBox { Text = t.Link ?? "", Padding = new Thickness(5), Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x30)), Foreground = Foreground, CaretBrush = Foreground };
        linkBox.LostFocus += (s, e) => { todo.Link = linkBox.Text.Trim(); save(); };
        linkRow.Children.Add(open); linkRow.Children.Add(lbl); linkRow.Children.Add(linkBox);
        DockPanel.SetDock(linkRow, Dock.Top); root.Children.Add(linkRow);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var add = Btn("Agregar fotos..."); add.Click += (s, e) => AddFiles();
        var paste = Btn("Pegar imagen"); paste.Click += (s, e) => PasteImage();
        var close = Btn("Cerrar"); close.Click += (s, e) => Close();
        bar.Children.Add(add); bar.Children.Add(paste); bar.Children.Add(close);
        DockPanel.SetDock(bar, Dock.Bottom); root.Children.Add(bar);

        root.Children.Add(new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
        Closing += (s, e) => { todo.Link = linkBox.Text.Trim(); save(); };
        Fill();
    }

    Button Btn(string text) => new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(10, 5, 10, 5), Cursor = Cursors.Hand };

    void OpenLink()
    {
        var l = linkBox.Text.Trim(); if (l.Length == 0) return;
        if (!l.Contains("://")) l = "https://" + l;
        if (!Uri.TryCreate(l, UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https")) { MessageBox.Show("Solo se abren links http o https."); return; }
        Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
    }

    void AddFiles()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp" };
        if (dlg.ShowDialog() != true) return;
        foreach (var f in dlg.FileNames)
        {
            var dest = Path.Combine(photoDir, Guid.NewGuid().ToString("N") + Path.GetExtension(f));
            File.Copy(f, dest); todo.Photos.Add(dest);
        }
        save(); Fill();
    }

    void PasteImage()
    {
        if (!Clipboard.ContainsImage()) { MessageBox.Show("No hay una imagen en el portapapeles."); return; }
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
            bi.BeginInit(); bi.UriSource = new Uri(p); bi.DecodePixelWidth = 200; bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit();
            var img = new Image { Source = bi, Width = 150, Height = 110, Stretch = Stretch.UniformToFill, Cursor = Cursors.Hand, ToolTip = "Clic: abrir. Clic derecho: quitar" };
            var path = p;
            img.MouseLeftButtonUp += (s, e) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            img.MouseRightButtonUp += (s, e) =>
            {
                if (MessageBox.Show("¿Quitar esta foto de la tarea?", "Quitar", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                todo.Photos.Remove(path); try { File.Delete(path); } catch { } save(); Fill();
            };
            wrap.Children.Add(new Border { Child = img, Margin = new Thickness(4), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) });
        }
        if (wrap.Children.Count == 0) wrap.Children.Add(new TextBlock { Text = "Sin fotos todavía.", Opacity = 0.6, Margin = new Thickness(4) });
    }
}
