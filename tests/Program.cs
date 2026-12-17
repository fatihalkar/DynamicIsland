using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DynamicIsland;
class Checks
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args is ["--background-test"])
        {
            BackgroundCheck.Run();
            return;
        }
        if (args is ["--spotify-cli-read"])
        {
            System.Threading.Tasks.Task.Run(async () =>
            {
                using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(12));
                var manager = await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var session = manager.GetCurrentSession();
                if (session == null || !session.SourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("No active Spotify session");
                var media = await session.TryGetMediaPropertiesAsync();
                var cli = SpotifyCli.Installed ?? throw new Exception("Spotify CLI not installed");
                var song = await cli.ReadAsync(media.Title, media.Artist, timeout.Token);
                Console.WriteLine($"{media.Title} — {media.Artist}, {session.GetPlaybackInfo().PlaybackStatus}, matched={song != null}, liked={song?.Liked}");
                if (song == null) { Environment.ExitCode = 2; return; }
            }).GetAwaiter().GetResult();
            return;
        }
        if (args is ["--spotify-read"])
        {
            System.Threading.Tasks.Task.Run(async () =>
            {
                var manager = await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var session = manager.GetCurrentSession();
                if (session == null || !session.SourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("No active Spotify session");
                var media = await session.TryGetMediaPropertiesAsync();
                var state = SpotifyDesktop.Read(media.Title, media.Artist, null) ?? throw new Exception("No Spotify window");
                var action = SpotifyDesktop.Inspect(state.Window, media.Title, media.Artist);
                Console.WriteLine($"Playback={session.GetPlaybackInfo().PlaybackStatus}, action={action}");
                if (action == SpotifyDesktop.ActionKind.Unknown) Environment.ExitCode = 2;
            }).GetAwaiter().GetResult();
            return;
        }
        SpotifyCliChecks.Run().GetAwaiter().GetResult();
        var app = new Application();
        var w = new MainWindow();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        void Invoke(string name, params object[] args) => typeof(MainWindow).GetMethod(name, flags).Invoke(w, args);
        FieldInfo Field(string name) => typeof(MainWindow).GetField(name, flags);
        void Check(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); }
        string Label(string name) => ((TextBlock)w.FindName(name)).Text;
        Check(Label("TrackName") == "Medya Yok", "XAML and idle state");
        Check(!((Button)w.FindName("LikeButton")).IsEnabled, "no idle like");
        var song = new WebSong("key", "Gece", "Sanatçı", false, "Spotify", 1);
        Check(Likes.Match([song], "Gece", "Sanatçı") == song, "single match");
        Check(Likes.Match([song], "Gece", "Other") == null, "different artist");
        Check(Likes.Match([song, song with { Tab = 2 }], song.Title, song.Artist) == null, "ambiguous tabs");
        Check(SpotifyDesktop.Classify("Beğenilen Şarkılar çalma listesine ekle") == SpotifyDesktop.ActionKind.Add, "Spotify add");
        Check(SpotifyDesktop.Classify("Çalma listesine ekle") == SpotifyDesktop.ActionKind.Manage, "Spotify playlist menu");
        Check(SpotifyDesktop.Classify("Bu çalma listesinde gizle") == SpotifyDesktop.ActionKind.Unknown, "reject hide button");
        Check(SpotifyDesktop.Matches("Kıyı", "Örnek Sanatçı", ["Kıyı","Örnek Sanatçı"]), "paused track without caption");
        Check(!SpotifyDesktop.Matches("Kıyı", "Örnek Sanatçı", ["Kıyı (Remix)","Örnek Sanatçı"]), "reject remix");
        Check(!SpotifyDesktop.Matches("Kıyı", "Örnek Sanatçı", ["Kıyı","Other"]), "reject different artist");
        Check(SpotifyDesktop.Desired(null) && SpotifyDesktop.Desired(false), "unknown status cannot remove");
        Check(!SpotifyDesktop.Desired(true), "remove only if previously confirmed");
        Invoke("ExpandIsland");
        Check(((Grid)w.FindName("expandedContent")).Visibility == Visibility.Visible, "expand");
        Field("duration").SetValue(w, 125.0);
        Field("playing").SetValue(w, true);
        Invoke("RenderProgress", 68.0);
        Check(Label("CurrentTime") == "1:08" && Label("TotalTime") == "2:05", "time");
        Invoke("RenderProgress", 180.0);
        Check(Label("CurrentTime") == "2:05", "upper bound");
        Invoke("RenderProgress", -1.0);
        Check(Label("CurrentTime") == "0:00", "lower bound");
        Invoke("UpdateTimer");
        var timer = (DispatcherTimer)Field("progressTimer").GetValue(w);
        Check(timer.IsEnabled, "timer active");
        Invoke("CollapseIsland");
        Check(!timer.IsEnabled, "collapse stops timer");
        Invoke("ResetUI");
        Check(Label("TotalTime") == "0:00", "reset");
        w.Close();
        Check((bool)Field("closed").GetValue(w), "close");
    }
}
