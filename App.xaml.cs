using System.Windows;

namespace DynamicIsland;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Contains("chrome-extension://pcbdcnkfacjkmifhegfnciiblpijebhb/"))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(MusicBridge.RunHost());
            return;
        }
        StartupUri = new Uri("MainWindow.xaml", UriKind.Relative);
        base.OnStartup(e);
    }
}
