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

public static class L
{
    public static bool En = Detect();
    public static string T(string es, string en) => En ? en : es;
    static bool Detect()
    {
        try
        {
            var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ControlDeHoras", "datos.json");
            if (File.Exists(f))
            {
                var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(f), "\"Lang\"\\s*:\\s*\"(es|en)\"");
                if (m.Success) return m.Groups[1].Value == "en";
            }
        }
        catch { }
        return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "es";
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
        p.Report((0.02, L.T("Cerrando el programa si está abierto...", "Closing the program if it is open...")));
        CloseApp();
        Directory.CreateDirectory(dir);
        var exe = Path.Combine(dir, ExeName);

        p.Report((0.05, L.T("Copiando archivos...", "Copying files...")));
        using (var rs = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.exe"))
        using (var fs = File.Create(exe))
        {
            var buf = new byte[1 << 20]; long done = 0, total = rs.Length; int n;
            while ((n = rs.Read(buf, 0, buf.Length)) > 0) { fs.Write(buf, 0, n); done += n; p.Report((0.05 + 0.75 * done / total, L.T("Copiando archivos...", "Copying files..."))); }
        }

        p.Report((0.82, L.T("Creando el desinstalador...", "Creating the uninstaller...")));
        var unin = Path.Combine(dir, "Desinstalar.exe");
        File.Copy(Environment.ProcessPath, unin, true);

        p.Report((0.88, L.T("Creando accesos directos...", "Creating shortcuts...")));
        if (desktop) Shortcut(DesktopLnk, exe, dir); else TryDelete(DesktopLnk);
        if (start) Shortcut(StartLnk, exe, dir); else TryDelete(StartLnk);

        p.Report((0.94, L.T("Registrando en Windows...", "Registering with Windows...")));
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
        p.Report((1.0, L.T("Listo.", "Done.")));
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

    const string BtnT = "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Grid><Border Background='{TemplateBinding Background}' CornerRadius='8'/><Border x:Name='hov' Background='#18FFFFFF' CornerRadius='8' Visibility='Hidden'/><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hov' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.35'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";

    public static Button Btn(string text, double w = 96) =>
        new Button { Content = text, Width = w, Height = 30, Margin = new Thickness(4, 0, 0, 0), Background = Panel, Foreground = Fg, BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand,
            Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(BtnT) };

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
    readonly Button back = UI.Btn("< Atrás"), next = UI.Btn("Siguiente >"), cancel = UI.Btn("Cancelar"), langBtn = UI.Btn("ES / EN", 70);
    TextBox dirBox; CheckBox cbDesk, cbStart, cbAuto, cbRun;
    ProgressBar bar; TextBlock status;
    int page; bool installing, finished;
    string dir = Core.DefaultDir; bool desk = true, start = true, auto, run = true;

    public SetupWindow()
    {
        UI.Setup(this, L.T("Instalar ", "Install ") + Core.AppName);
        var root = new DockPanel();
        DockPanel.SetDock(headerHost, Dock.Top);
        var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(16, 10, 16, 12) };
        foot.Children.Add(langBtn); foot.Children.Add(new Border { Width = 70 }); foot.Children.Add(back); foot.Children.Add(next); foot.Children.Add(cancel);
        next.Background = UI.Accent; langBtn.Click += (s, e) => { if (page == 2) return; L.En = !L.En; Go(page); };
        var footB = new Border { Child = foot, Background = UI.Panel }; DockPanel.SetDock(footB, Dock.Bottom);
        root.Children.Add(headerHost); root.Children.Add(footB); root.Children.Add(body);
        Content = root;

        back.Click += (s, e) => Go(page - 1);
        next.Click += (s, e) => { if (page == 3) { Finish(); } else Go(page + 1); };
        cancel.Click += (s, e) => Close();
        Closing += (s, e) =>
        {
            if (installing) { e.Cancel = true; return; }
            if (!finished && MessageBox.Show(L.T("¿Cancelar la instalación?", "Cancel the installation?"), L.T("Instalador", "Installer"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) e.Cancel = true;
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
        if (p == 2 && (dir.Length == 0 || !Path.IsPathRooted(dir))) { MessageBox.Show(L.T("Elige una carpeta válida.", "Choose a valid folder.")); return; }
        page = p;
        back.Content = L.T("< Atrás", "< Back"); cancel.Content = L.T("Cancelar", "Cancel"); langBtn.Content = L.En ? "EN / ES" : "ES / EN";
        back.IsEnabled = p == 1; cancel.IsEnabled = p < 3; next.IsEnabled = true; next.Content = L.T("Siguiente >", "Next >");
        var sp = new StackPanel();
        switch (p)
        {
            case 0:
                headerHost.Child = UI.Header(L.T("Bienvenido", "Welcome"), L.T("Asistente de instalación de ", "Setup wizard for ") + Core.AppName + " " + Core.Version);
                sp.Children.Add(UI.Text(L.T("Este asistente instalará Control de Horas en tu equipo.", "This wizard will install Control de Horas on your computer."), 14));
                sp.Children.Add(UI.Text(L.T("Es un contador de tiempo de trabajo con Iniciar, Pausa y Detener, tarifa por hora, lista de tareas con links y fotos, y un informe de horas.", "It is a work time tracker with Start, Pause and Stop, an hourly rate, a task list with links and photos, and an hours report."), 13, false, UI.Dim));
                sp.Children.Add(UI.Text(L.T("No necesita permisos de administrador. Tus datos quedan guardados en tu perfil de usuario.", "It does not need administrator rights. Your data is stored in your user profile."), 13, false, UI.Dim));
                sp.Children.Add(UI.Text(L.T("Pulsa Siguiente para continuar.", "Press Next to continue."), 13));
                break;
            case 1:
                headerHost.Child = UI.Header(L.T("Opciones de instalación", "Installation options"), L.T("Elige dónde instalar y qué accesos directos crear", "Choose where to install and which shortcuts to create"));
                sp.Children.Add(UI.Text(L.T("Carpeta de destino:", "Destination folder:"), 13, true, null, 4));
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
                var br = UI.Btn(L.T("Examinar...", "Browse..."), 90); DockPanel.SetDock(br, Dock.Right);
                dirBox = new TextBox { Text = dir, Padding = new Thickness(5), Background = UI.Field, Foreground = UI.Fg, CaretBrush = UI.Fg };
                br.Click += (s, e) => { var d = new OpenFolderDialog { Title = L.T("Carpeta de instalación", "Installation folder") }; if (d.ShowDialog() == true) dirBox.Text = Path.Combine(d.FolderName, "ControlDeHoras"); };
                row.Children.Add(br); row.Children.Add(dirBox);
                sp.Children.Add(row);
                cbDesk = UI.Check(L.T("Crear acceso directo en el Escritorio", "Create a Desktop shortcut"), desk);
                cbStart = UI.Check(L.T("Crear acceso directo en el menú Inicio", "Create a Start menu shortcut"), start);
                cbAuto = UI.Check(L.T("Abrir automáticamente al iniciar Windows", "Open automatically when Windows starts"), auto);
                sp.Children.Add(cbDesk); sp.Children.Add(cbStart); sp.Children.Add(cbAuto);
                next.Content = L.T("Instalar", "Install");
                break;
            case 2:
                headerHost.Child = UI.Header(L.T("Instalando", "Installing"), L.T("Espera un momento mientras se copian los archivos", "Please wait while the files are copied"));
                status = UI.Text(L.T("Preparando...", "Preparing..."), 13);
                bar = new ProgressBar { Height = 18, Maximum = 1, Margin = new Thickness(0, 20, 0, 8) };
                sp.Children.Add(bar); sp.Children.Add(status);
                back.IsEnabled = false; next.IsEnabled = false; cancel.IsEnabled = false;
                body.Child = sp; RunInstall(); return;
            case 3:
                finished = true;
                headerHost.Child = UI.Header(L.T("Instalación completa", "Installation complete"), Core.AppName + L.T(" quedó instalado", " is installed"));
                sp.Children.Add(UI.Text(L.T("Todo listo. Puedes abrirlo desde el acceso directo o desde el menú Inicio.", "All set. You can open it from the shortcut or the Start menu."), 14));
                sp.Children.Add(UI.Text(L.T("Para desinstalarlo: Configuración de Windows > Aplicaciones > Control de Horas.", "To uninstall it: Windows Settings > Apps > Control de Horas."), 12, false, UI.Dim));
                cbRun = UI.Check(L.T("Abrir Control de Horas ahora", "Open Control de Horas now"), run); sp.Children.Add(cbRun);
                back.IsEnabled = false; cancel.IsEnabled = false; next.Content = L.T("Finalizar", "Finish");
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
            MessageBox.Show(L.T("No se pudo instalar:", "Could not install:") + "\n" + ex.Message, "Error");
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
    readonly CheckBox cbData = UI.Check(L.T("Borrar también mis datos, tareas y fotos", "Also delete my data, tasks and photos"), false);
    readonly Button go = UI.Btn(L.T("Desinstalar", "Uninstall")), cancel = UI.Btn(L.T("Cancelar", "Cancel"));
    bool done;

    public UninstallWindow()
    {
        UI.Setup(this, L.T("Desinstalar ", "Uninstall ") + Core.AppName); Height = 320;
        var root = new DockPanel();
        var h = UI.Header(L.T("Desinstalar", "Uninstall"), L.T("Se quitará ", "") + Core.AppName + L.T(" de este equipo", " will be removed from this computer")); DockPanel.SetDock(h, Dock.Top);
        var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(16, 10, 16, 12) };
        foot.Children.Add(go); foot.Children.Add(cancel);
        var footB = new Border { Child = foot, Background = UI.Panel }; DockPanel.SetDock(footB, Dock.Bottom);
        var sp = new StackPanel { Margin = new Thickness(24, 16, 24, 8) };
        sp.Children.Add(UI.Text(L.T("Se borrarán el programa y sus accesos directos.", "The program and its shortcuts will be deleted."), 14));
        sp.Children.Add(UI.Text(L.T("Por defecto se conservan tus horas, tareas y fotos por si lo vuelves a instalar.", "By default your hours, tasks and photos are kept in case you reinstall."), 12, false, UI.Dim));
        sp.Children.Add(cbData);
        root.Children.Add(h); root.Children.Add(footB); root.Children.Add(sp);
        Content = root;
        cancel.Click += (s, e) => Close();
        go.Background = UI.Accent; go.Click += (s, e) => Run();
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
            MessageBox.Show(L.T("Control de Horas se desinstaló.", "Control de Horas was uninstalled."), L.T("Listo", "Done"));
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 >nul & del /f /q \"{self}\" & rmdir \"{dir}\"") { CreateNoWindow = true, UseShellExecute = false });
            Close();
        }
        catch (Exception ex) { MessageBox.Show(L.T("No se pudo desinstalar:", "Could not uninstall:") + "\n" + ex.Message, "Error"); }
    }
}
