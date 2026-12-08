using System.Threading;
using System.Windows;

namespace ControlDeHoras;

public partial class App : Application
{
    Mutex mutex;
    void App_Startup(object sender, StartupEventArgs e)
    {
        string suffix = string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CONTROL_DE_HORAS_DATA")) ? "" : "_alt";
        mutex = new Mutex(true, "ControlDeHoras_SingleInstance" + suffix, out bool isNew);
        var showEv = new EventWaitHandle(false, EventResetMode.AutoReset, "ControlDeHoras_Show" + suffix);
        if (!isNew) { showEv.Set(); Shutdown(); return; }   // the app is already running: bring it to the front
        var win = new MainWindow();
        win.Show();
        new Thread(() =>
        {
            while (showEv.WaitOne())
            {
                try { Dispatcher.Invoke(() => win.ShowFromTray()); } catch { return; }
            }
        }) { IsBackground = true }.Start();
    }
}
