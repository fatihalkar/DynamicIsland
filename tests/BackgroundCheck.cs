using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using DynamicIsland;

internal static class BackgroundCheck
{
    public static void Run()
    {
        var app = new Application();
        var panel = new StackPanel();
        foreach (string name in new[] { "Song", "Artist" })
        {
            var link = new Hyperlink(new Run(name)) { NavigateUri = new Uri("https://example.com") };
            AutomationProperties.SetName(link, name);
            panel.Children.Add(new TextBlock(link));
        }
        int presses = 0;
        var button = new Button { Content = "Add to Liked Songs" };
        button.Click += (_, _) => { presses++; button.Content = "Remove from Liked Songs"; };
        panel.Children.Add(button);
        var bar = new GroupBox { Content = new GroupBox { Content = panel } };
        AutomationProperties.SetName(bar, "Now playing bar");
        var window = new Window { Content = bar, ShowActivated = false, ShowInTaskbar = false,
            WindowState = WindowState.Minimized, Title = "Dynamic Island test", Width = 300, Height = 130 };
        bool shown = false;
        window.StateChanged += (_, _) => shown |= window.WindowState != WindowState.Minimized;
        window.Activated += (_, _) => shown = true;
        window.Loaded += async (_, _) =>
        {
            try
            {
                await Task.Delay(350);
                if (window.WindowState != WindowState.Minimized) throw new Exception("test did not start minimized");
                shown = false;
                var handle = new WindowInteropHelper(window).Handle;
                await Task.Run(async () =>
                {
                    try
                    {
                        await SpotifyDesktop.ChangeInPlayerAsync(handle, "Old", "Artist", false, default);
                        throw new Exception("stale player not rejected");
                    }
                    catch (SpotifyDesktop.PlayerUnavailableException) { Console.WriteLine("PASS stale player rejected"); }
                    var liked = await SpotifyDesktop.ChangeInPlayerAsync(handle, "Song", "Artist", false, default);
                    if (liked != true) throw new Exception("like not confirmed");
                });
                if (shown || window.WindowState != WindowState.Minimized || presses != 1)
                    throw new Exception($"Activation={shown}, state={window.WindowState}, presses={presses}");
                Console.WriteLine("PASS one click confirmed without restore or activation");
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode = 1; }
            finally { window.Close(); }
        };
        app.Run(window);
    }
}
