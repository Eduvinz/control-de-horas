using System.Threading;
using System.Windows;

namespace ControlDeHoras;

public partial class App : Application
{
    Mutex mutex;
    void App_Startup(object sender, StartupEventArgs e)
    {
        mutex = new Mutex(true, "ControlDeHoras_SingleInstance" + (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CONTROL_DE_HORAS_DATA")) ? "" : "_alt"), out bool nuevo);
        if (!nuevo) { Shutdown(); return; }
        new MainWindow().Show();
    }
}
