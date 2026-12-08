using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Instalador;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        Window w = args.Any(a => a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) ? new UninstallWindow() : new SetupWindow();
        app.Run(w);
    }
}

public static class Core
{
    public const string AppName = "Control de Horas";
    public const string Version = "1.0.0";
    public const string ExeName = "ControlDeHoras.exe";
    public const string UninstKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ControlDeHoras";
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static string DefaultDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ControlDeHoras");
    public static string DesktopLnk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");
    public static string StartLnk => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");
    public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ControlDeHoras");

    public static void CloseApp()
    {
        foreach (var p in Process.GetProcessesByName("ControlDeHoras"))
        {
            try { p.CloseMainWindow(); if (!p.WaitForExit(3000)) p.Kill(); } catch { }
        }
    }

    public static void Shortcut(string lnk, string target, string wd)
    {
        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic l = sh.CreateShortcut(lnk);
        l.TargetPath = target; l.WorkingDirectory = wd; l.IconLocation = target + ",0"; l.Description = AppName;
        l.Save();
    }

    public static void Install(string dir, bool desktop, bool start, bool auto, IProgress<(double, string)> p)
    {
        p.Report((0.02, "Cerrando el programa si está abierto..."));
        CloseApp();
        Directory.CreateDirectory(dir);
        var exe = Path.Combine(dir, ExeName);

        p.Report((0.05, "Copiando archivos..."));
        using (var rs = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.exe"))
        using (var fs = File.Create(exe))
        {
            var buf = new byte[1 << 20]; long done = 0, total = rs.Length; int n;
            while ((n = rs.Read(buf, 0, buf.Length)) > 0) { fs.Write(buf, 0, n); done += n; p.Report((0.05 + 0.75 * done / total, "Copiando archivos...")); }
        }

        p.Report((0.82, "Creando el desinstalador..."));
        var unin = Path.Combine(dir, "Desinstalar.exe");
        File.Copy(Environment.ProcessPath, unin, true);

        p.Report((0.88, "Creando accesos directos..."));
        if (desktop) Shortcut(DesktopLnk, exe, dir); else TryDelete(DesktopLnk);
        if (start) Shortcut(StartLnk, exe, dir); else TryDelete(StartLnk);

        p.Report((0.94, "Registrando en Windows..."));
        using (var k = Registry.CurrentUser.CreateSubKey(UninstKey))
        {
            k.SetValue("DisplayName", AppName);
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", "Eduvinz");
            k.SetValue("DisplayIcon", exe + ",0");
            k.SetValue("InstallLocation", dir);
            k.SetValue("UninstallString", "\"" + unin + "\" /uninstall");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 512), RegistryValueKind.DWord);
        }
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (auto) k.SetValue("ControlDeHoras", "\"" + exe + "\""); else k.DeleteValue("ControlDeHoras", false);
        }
        p.Report((1.0, "Listo."));
    }

    public static void TryDelete(string f) { try { if (File.Exists(f)) File.Delete(f); } catch { } }
}

public static class UI
{
    public static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1F));
    public static readonly Brush Panel = new SolidColorBrush(Color.FromRgb(0x25, 0x25, 0x2B));
    public static readonly Brush Fg = new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xF2));
    public static readonly Brush Dim = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0xA6));
    public static readonly Brush Accent = new SolidColorBrush(Color.FromRgb(0x2F, 0x5F, 0x9E));
    public static readonly Brush Field = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x30));

    public static void Setup(Window w, string title)
    {
        w.Title = title; w.Width = 560; w.Height = 400; w.ResizeMode = ResizeMode.NoResize;
        w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.Background = Bg; w.Foreground = Fg; w.FontFamily = new FontFamily("Segoe UI"); w.FontSize = 13;
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico");
        var ms = new MemoryStream(); s.CopyTo(ms); ms.Position = 0;
        w.Icon = BitmapFrame.Create(ms);
    }

    public static Button Btn(string text, double w = 96) =>
        new Button { Content = text, Width = w, Height = 30, Margin = new Thickness(4, 0, 0, 0), Background = Panel, Foreground = Fg, Cursor = System.Windows.Input.Cursors.Hand };

    public static TextBlock Text(string t, double size = 13, bool bold = false, Brush c = null, double bottom = 8) =>
        new TextBlock { Text = t, FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Foreground = c ?? Fg, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, bottom) };

    public static CheckBox Check(string t, bool on) =>
        new CheckBox { Content = t, IsChecked = on, Foreground = Fg, Margin = new Thickness(0, 4, 0, 4) };

    public static Border Header(string title, string sub)
    {
        var sp = new StackPanel { Margin = new Thickness(24, 14, 24, 12) };
        sp.Children.Add(Text(title, 20, true, null, 2));
        sp.Children.Add(Text(sub, 12, false, Dim, 0));
        return new Border { Background = Panel, Child = sp };
    }
}

public class SetupWindow : Window
{
    readonly Border headerHost = new(); readonly Border body = new() { Margin = new Thickness(24, 16, 24, 8) };
    readonly Button back = UI.Btn("< Atrás"), next = UI.Btn("Siguiente >"), cancel = UI.Btn("Cancelar");
    TextBox dirBox; CheckBox cbDesk, cbStart, cbAuto, cbRun;
    ProgressBar bar; TextBlock status;
    int page; bool installing, finished;
    string dir = Core.DefaultDir; bool desk = true, start = true, auto, run = true;

    public SetupWindow()
    {
        UI.Setup(this, "Instalar " + Core.AppName);
        var root = new DockPanel();
        DockPanel.SetDock(headerHost, Dock.Top);
        var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(16, 10, 16, 12) };
        foot.Children.Add(back); foot.Children.Add(next); foot.Children.Add(cancel);
        var footB = new Border { Child = foot, Background = UI.Panel }; DockPanel.SetDock(footB, Dock.Bottom);
        root.Children.Add(headerHost); root.Children.Add(footB); root.Children.Add(body);
        Content = root;

        back.Click += (s, e) => Go(page - 1);
        next.Click += (s, e) => { if (page == 3) { Finish(); } else Go(page + 1); };
        cancel.Click += (s, e) => Close();
        Closing += (s, e) =>
        {
            if (installing) { e.Cancel = true; return; }
            if (!finished && MessageBox.Show("¿Cancelar la instalación?", "Instalador", MessageBoxButton.YesNo) != MessageBoxResult.Yes) e.Cancel = true;
        };
        Go(0);
    }

    void Collect()
    {
        if (dirBox != null) dir = dirBox.Text.Trim();
        if (cbDesk != null) { desk = cbDesk.IsChecked == true; start = cbStart.IsChecked == true; auto = cbAuto.IsChecked == true; }
    }

    void Go(int p)
    {
        Collect();
        if (p == 2 && (dir.Length == 0 || !Path.IsPathRooted(dir))) { MessageBox.Show("Elige una carpeta válida."); return; }
        page = p;
        back.IsEnabled = p == 1; cancel.IsEnabled = p < 3; next.IsEnabled = true; next.Content = "Siguiente >";
        var sp = new StackPanel();
        switch (p)
        {
            case 0:
                headerHost.Child = UI.Header("Bienvenido", "Asistente de instalación de " + Core.AppName + " " + Core.Version);
                sp.Children.Add(UI.Text("Este asistente instalará Control de Horas en tu equipo.", 14));
                sp.Children.Add(UI.Text("Es un contador de tiempo de trabajo con Iniciar, Pausa y Detener, tarifa por hora, lista de tareas con links y fotos, y un informe de horas.", 13, false, UI.Dim));
                sp.Children.Add(UI.Text("No necesita permisos de administrador. Tus datos quedan guardados en tu perfil de usuario.", 13, false, UI.Dim));
                sp.Children.Add(UI.Text("Pulsa Siguiente para continuar.", 13));
                break;
            case 1:
                headerHost.Child = UI.Header("Opciones de instalación", "Elige dónde instalar y qué accesos directos crear");
                sp.Children.Add(UI.Text("Carpeta de destino:", 13, true, null, 4));
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
                var br = UI.Btn("Examinar...", 90); DockPanel.SetDock(br, Dock.Right);
                dirBox = new TextBox { Text = dir, Padding = new Thickness(5), Background = UI.Field, Foreground = UI.Fg, CaretBrush = UI.Fg };
                br.Click += (s, e) => { var d = new OpenFolderDialog { Title = "Carpeta de instalación" }; if (d.ShowDialog() == true) dirBox.Text = Path.Combine(d.FolderName, "ControlDeHoras"); };
                row.Children.Add(br); row.Children.Add(dirBox);
                sp.Children.Add(row);
                cbDesk = UI.Check("Crear acceso directo en el Escritorio", desk);
                cbStart = UI.Check("Crear acceso directo en el menú Inicio", start);
                cbAuto = UI.Check("Abrir automáticamente al iniciar Windows", auto);
                sp.Children.Add(cbDesk); sp.Children.Add(cbStart); sp.Children.Add(cbAuto);
                next.Content = "Instalar";
                break;
            case 2:
                headerHost.Child = UI.Header("Instalando", "Espera un momento mientras se copian los archivos");
                status = UI.Text("Preparando...", 13);
                bar = new ProgressBar { Height = 18, Maximum = 1, Margin = new Thickness(0, 20, 0, 8) };
                sp.Children.Add(bar); sp.Children.Add(status);
                back.IsEnabled = false; next.IsEnabled = false; cancel.IsEnabled = false;
                body.Child = sp; RunInstall(); return;
            case 3:
                finished = true;
                headerHost.Child = UI.Header("Instalación completa", Core.AppName + " quedó instalado");
                sp.Children.Add(UI.Text("Todo listo. Puedes abrirlo desde el acceso directo o desde el menú Inicio.", 14));
                sp.Children.Add(UI.Text("Para desinstalarlo: Configuración de Windows > Aplicaciones > Control de Horas.", 12, false, UI.Dim));
                cbRun = UI.Check("Abrir Control de Horas ahora", run); sp.Children.Add(cbRun);
                back.IsEnabled = false; cancel.IsEnabled = false; next.Content = "Finalizar";
                break;
        }
        body.Child = sp;
    }

    async void RunInstall()
    {
        installing = true;
        var prog = new Progress<(double, string)>(t => { bar.Value = t.Item1; status.Text = t.Item2; });
        try
        {
            await Task.Run(() => Core.Install(dir, desk, start, auto, prog));
            installing = false; Go(3);
        }
        catch (Exception ex)
        {
            installing = false;
            MessageBox.Show("No se pudo instalar:\n" + ex.Message, "Error");
            Go(1);
        }
    }

    void Finish()
    {
        run = cbRun.IsChecked == true;
        if (run) { try { Process.Start(new ProcessStartInfo(Path.Combine(dir, Core.ExeName)) { UseShellExecute = true, WorkingDirectory = dir }); } catch { } }
        Close();
    }
}

public class UninstallWindow : Window
{
    readonly CheckBox cbData = UI.Check("Borrar también mis datos, tareas y fotos", false);
    readonly Button go = UI.Btn("Desinstalar"), cancel = UI.Btn("Cancelar");
    bool done;

    public UninstallWindow()
    {
        UI.Setup(this, "Desinstalar " + Core.AppName); Height = 320;
        var root = new DockPanel();
        var h = UI.Header("Desinstalar", "Se quitará " + Core.AppName + " de este equipo"); DockPanel.SetDock(h, Dock.Top);
        var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(16, 10, 16, 12) };
        foot.Children.Add(go); foot.Children.Add(cancel);
        var footB = new Border { Child = foot, Background = UI.Panel }; DockPanel.SetDock(footB, Dock.Bottom);
        var sp = new StackPanel { Margin = new Thickness(24, 16, 24, 8) };
        sp.Children.Add(UI.Text("Se borrarán el programa y sus accesos directos.", 14));
        sp.Children.Add(UI.Text("Por defecto se conservan tus horas, tareas y fotos por si lo vuelves a instalar.", 12, false, UI.Dim));
        sp.Children.Add(cbData);
        root.Children.Add(h); root.Children.Add(footB); root.Children.Add(sp);
        Content = root;
        cancel.Click += (s, e) => Close();
        go.Click += (s, e) => Run();
    }

    void Run()
    {
        try
        {
            Core.CloseApp();
            string dir = Path.GetDirectoryName(Environment.ProcessPath);
            Core.TryDelete(Core.DesktopLnk); Core.TryDelete(Core.StartLnk);
            Registry.CurrentUser.DeleteSubKeyTree(Core.UninstKey, false);
            using (var k = Registry.CurrentUser.OpenSubKey(Core.RunKey, true)) k?.DeleteValue("ControlDeHoras", false);
            Core.TryDelete(Path.Combine(dir, Core.ExeName));
            if (cbData.IsChecked == true) { try { Directory.Delete(Core.DataDir, true); } catch { } }
            var self = Environment.ProcessPath;
            done = true;
            MessageBox.Show("Control de Horas se desinstaló.", "Listo");
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 >nul & del /f /q \"{self}\" & rmdir \"{dir}\"") { CreateNoWindow = true, UseShellExecute = false });
            Close();
        }
        catch (Exception ex) { MessageBox.Show("No se pudo desinstalar:\n" + ex.Message, "Error"); }
    }
}
