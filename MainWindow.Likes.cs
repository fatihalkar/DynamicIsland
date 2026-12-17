using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace DynamicIsland;

internal static class Likes
{
    internal static bool Same(string a, string b) => string.Equals(a.Trim().Normalize(), b.Trim().Normalize(),
        StringComparison.OrdinalIgnoreCase);

    internal static WebSong? Match(IEnumerable<WebSong> items, string title, string artist)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist)) return null;
        var matches = items.Where(x => !string.IsNullOrWhiteSpace(x.Key) && Same(x.Title, title)
            && Same(x.Artist, artist)).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
}

public partial class MainWindow
{
    private record TargetPlayer(string Service, nint Window, bool? Liked, string? Browser = null, WebSong? Song = null, SpotifyCli.Track? SpotifyTrack = null);
    private bool? confirmedSpotifyLike;
    private static bool IsSpotify(string app) => app.StartsWith("spotify", StringComparison.OrdinalIgnoreCase)
        || app.EndsWith("\\spotify.exe", StringComparison.OrdinalIgnoreCase);
    private TargetPlayer? likeTarget;
    private (string Title, string Artist, string Album)? likeTrack;
    private CancellationTokenSource? pendingLike;
    private bool sendingLike;

    private void ClearLike()
    {
        pendingLike?.Cancel();
        pendingLike = null;
        likeTrack = null;
        sendingLike = false;
        ShowLike(null, "Çalan parça bekleniyor");
    }

    private void ShowLike(TargetPlayer? target, string? message = null)
    {
        likeTarget = target;
        LikeButton.IsEnabled = target != null && !sendingLike;
        Heart.Opacity = LikeButton.IsEnabled ? 1 : .38;
        Heart.Stroke = target?.Liked == true ? Brushes.HotPink : Brushes.White;
        Heart.Fill = target?.Liked == true ? Brushes.HotPink : Brushes.Transparent;
        LikeButton.ToolTip = message ?? target?.Service + (target?.Liked switch
        {
            true => " • Beğeniyi kaldır",
            false => " • Beğenilenlere ekle",
            _ => " • Beğenilenleri kontrol et ve eksikse ekle"
        });
        System.Windows.Automation.AutomationProperties.SetName(LikeButton, LikeButton.ToolTip.ToString());
    }

    private static async Task<TargetPlayer?> ResolveLike(string app, string title, string artist, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist)) return null;
        var id = app.ToLowerInvariant();
        string? browser = id.Contains("chrome") ? "chrome" : id.Contains("edge") ? "edge" : null;
        if (browser != null)
        {
            var songs = await MusicBridge.QueryAsync(browser, new("read"), token);
            var song = Likes.Match(songs, title, artist);
            return song == null ? null : new(song.Service, 0, song.Liked, browser, song);
        }
        if (id.Contains("youtube") || id.Contains("ytmd") || id.Contains("pear"))
        {
            var result = DesktopLikes.YouTube(title, artist, 0, null, token);
            if (result is { } player) return new("YouTube Music", player.Window, player.Liked);
        }
        return null;
    }

    private void RefreshLike()
    {
        if (!sendingLike) RunLike(null);
    }

    private void Like_Click(object sender, RoutedEventArgs e)
    {
        if (likeTarget == null || sendingLike || likeTrack != track) return;
        RunLike(likeTarget);
    }

    private async void RunLike(TargetPlayer? previous)
    {
        if (closed || session == null || track is not { } song) return;
        pendingLike?.Cancel();
        using var operation = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        pendingLike = operation;
        var token = operation.Token;
        likeTrack = song;
        sendingLike = previous != null;
        ShowLike(null, sendingLike ? "İşleniyor…" : "Beğeni durumu aranıyor…");
        string? message = null;
        TargetPlayer? result = null;
        try
        {
            var app = session.SourceAppUserModelId;
            if (IsSpotify(app))
            {
                if (SpotifyCli.Installed is { } cli)
                {
                    if (manager?.GetCurrentSession()?.SourceAppUserModelId != app) return;
                    var selected = previous?.SpotifyTrack;
                    var updated = await Task.Run(() => selected == null
                        ? cli.ReadAsync(song.Title, song.Artist, token)
                        : cli.ChangeAsync(selected, song.Title, song.Artist, token), token);
                    token.ThrowIfCancellationRequested();
                    if (pendingLike != operation || track != song) return;
                    if (updated == null)
                    {
                        message = "Spotify parçası veya kitaplık durumu doğrulanamadı. Tekrar kontrol et.";
                        return;
                    }
                    confirmedSpotifyLike = updated.Liked;
                    result = new("Spotify", 0, updated.Liked, SpotifyTrack: updated);
                    return;
                }
                if (previous?.SpotifyTrack != null) return;
                if (previous == null)
                {
                    var state = await Task.Run(() => SpotifyDesktop.Read(song.Title, song.Artist, confirmedSpotifyLike), token)
                        .WaitAsync(token);
                    if (state == null) message = "Spotify penceresi bulunamadı.";
                    else result = new("Spotify", state.Window, state.Liked);
                    return;
                }
                if (manager?.GetCurrentSession()?.SourceAppUserModelId != app) return;
                var live = await session.TryGetMediaPropertiesAsync().AsTask(token);
                if (live == null || !Likes.Same(live.Title, song.Title) || !Likes.Same(live.Artist, song.Artist)
                    || !Likes.Same(live.AlbumTitle, song.Album)) return;
                var target = new SpotifyDesktop.State(previous.Window, previous.Liked);
                var liked = await Task.Run(() => SpotifyDesktop.ChangeAsync(target, song.Title, song.Artist, token), token)
                    .WaitAsync(token);
                token.ThrowIfCancellationRequested();
                if (pendingLike != operation || track != song) return;
                confirmedSpotifyLike = liked;
                result = previous with { Liked = liked };
                if (liked == null) message = "Parça veya beğeni doğrulanamadı. Spotify penceresini kontrol et.";
                return;
            }
            var current = await Task.Run(() => ResolveLike(app, song.Title, song.Artist, token), token).WaitAsync(token);
            token.ThrowIfCancellationRequested();
            if (track != song || closed) return;
            if (current == null)
                message = "Oynatıcı doğrulanamadı. Web için eklentiyi kontrol et.";
            else if (previous == null) result = current;
            else if (current != previous || manager?.GetCurrentSession() != session)
            {
                message = "Parça veya beğeni değişti. Tekrar kontrol et.";
                result = current;
            }
            else if (current.Song is { } web)
            {
                var items = await MusicBridge.QueryAsync(current.Browser!, new("change", web.Tab, web.Key, web.Liked), token);
                var updated = Likes.Match(items, song.Title, song.Artist);
                if (updated != null && updated.Key == web.Key && updated.Tab == web.Tab && updated.Liked != web.Liked)
                    result = current with { Song = updated, Liked = updated.Liked };
                else message = "Değişiklik doğrulanamadı. Oynatıcıdan kontrol et.";
            }
            else
            {
                var clicked = await Task.Run(() => DesktopLikes.YouTube(song.Title, song.Artist,
                    current.Window, current.Liked, token), token).WaitAsync(token);
                await Task.Delay(450, token);
                var after = await Task.Run(() => ResolveLike(app, song.Title, song.Artist, token), token).WaitAsync(token);
                if (clicked != null && after != null && after.Window == current.Window && after.Liked != current.Liked) result = after;
                else message = "YouTube Music değişikliği doğrulanamadı.";
            }
        }
        catch (SpotifyDesktop.PlayerUnavailableException)
        {
            message = "Spotify arka planda parçayı güncellemedi. Beğeni değiştirilmedi.";
            result = previous;
        }
        catch (Exception ex)
        {
            Trace.TraceWarning("Beğeni bağlantısı: {0}", ex.Message);
            message = "Oynatıcı yanıt vermedi. Tekrar açarak kontrol et.";
        }
        finally
        {
            if (pendingLike == operation)
            {
                pendingLike = null;
                sendingLike = false;
                ShowLike(track == song ? result : null, message);
                if (previous?.Service == "Spotify" && message != null)
                    Heart.Stroke = Brushes.Orange;
            }
        }
    }
}
