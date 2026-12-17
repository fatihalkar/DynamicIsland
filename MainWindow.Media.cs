using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace DynamicIsland;

public partial class MainWindow
{
    private Manager? manager;
    private Session? session;
    private readonly DispatcherTimer mediaTimer = new();
    private int revision;
    private int retries;
    private bool refreshing;
    private bool reloadCover;
    private (string Title, string Artist, string Album)? track;

    private async Task InitializeMediaAsync()
    {
        mediaTimer.Tick += MediaTick;
        progressTimer.Tick += ProgressTick;
        try
        {
            var result = await Manager.RequestAsync();
            if (closed) return;
            manager = result;
            manager.CurrentSessionChanged += SessionChanged;
            SyncSession();
        }
        catch (Exception ex) { Trace.TraceError("Medya başlatılamadı: {0}", ex); }
    }

    private void SessionChanged(Manager sender, CurrentSessionChangedEventArgs args)
        => Dispatcher.InvokeAsync(SyncSession);

    private void SyncSession()
    {
        if (closed || manager == null) return;
        try
        {
            var next = manager.GetCurrentSession();
            if (ReferenceEquals(session, next)) return;
            DetachSession();
            ResetUI();
            session = next;
            if (next == null) return;
            next.MediaPropertiesChanged += MetadataChanged;
            next.PlaybackInfoChanged += PlaybackChanged;
            next.TimelinePropertiesChanged += TimelineChanged;
            SyncPlayback();
            RequestMetadata(true);
        }
        catch (Exception ex) { Trace.TraceWarning("Medya oturumu: {0}", ex); }
    }

    private void DetachSession()
    {
        revision++;
        mediaTimer.Stop();
        progressTimer.Stop();
        var previous = session;
        session = null;
        if (previous == null) return;
        TryDetach(() => previous.MediaPropertiesChanged -= MetadataChanged);
        TryDetach(() => previous.PlaybackInfoChanged -= PlaybackChanged);
        TryDetach(() => previous.TimelinePropertiesChanged -= TimelineChanged);
    }

    private static void TryDetach(Action remove)
    {
        try { remove(); }
        catch (Exception ex) { Trace.TraceWarning("Medya aboneliği: {0}", ex); }
    }

    private void StopMedia()
    {
        ClearLike();
        DetachSession();
        if (manager != null) TryDetach(() => manager.CurrentSessionChanged -= SessionChanged);
        manager = null;
        mediaTimer.Tick -= MediaTick;
        progressTimer.Tick -= ProgressTick;
        StopScrollingAnimation();
    }

    private void MetadataChanged(Session sender, MediaPropertiesChangedEventArgs args)
        => Dispatcher.InvokeAsync(() => { if (sender == session) RequestMetadata(true); });

    private void PlaybackChanged(Session sender, PlaybackInfoChangedEventArgs args)
        => Dispatcher.InvokeAsync(() => { if (sender == session) SyncPlayback(); });

    private void TimelineChanged(Session sender, TimelinePropertiesChangedEventArgs args)
        => Dispatcher.InvokeAsync(() => { if (sender == session) SyncTimeline(); });

    private void ResetUI()
    {
        confirmedSpotifyLike = null;
        track = null;
        ClearLike();
        retries = 0;
        ResetProgress();
        TrackName.Text = "Medya Yok";
        ArtistName.Text = "Bekleniyor...";
        SmallScrollingText.Text = "Medya Yok";
        SmallArtist.Text = "Bekleniyor...";
        UpdateIndicator();
        PlayPauseIcon.Data = Geometry.Parse(ICON_PLAY);
        PlayPauseIcon.Margin = new Thickness(2, 0, 0, 0);
        SetArtwork(null);
    }

    private void MediaTick(object? sender, EventArgs e)
    {
        SyncPlayback();
        RequestMetadata(false);
    }

    // Birden fazla bildirim gelirse yalnızca en son sonucu göster.
    private async void RequestMetadata(bool changed)
    {
        if (session == null) return;
        mediaTimer.Stop();
        if (changed)
        {
            revision++;
            ClearLike();
            reloadCover = true;
            retries = 0;
        }
        if (refreshing) return;
        refreshing = true;
        try
        {
            while (session is { } source)
            {
                int version = revision;
                try
                {
                    var props = await source.TryGetMediaPropertiesAsync().AsTask()
                        .WaitAsync(TimeSpan.FromSeconds(5));
                    if (version != revision) continue;
                    if (props == null) break;
                    var key = (props.Title, props.Artist, props.AlbumTitle);
                    if (track != key)
                    {
                        if (isAdjustingProgress) ProgressBar.ReleaseMouseCapture();
                        seekId++;
                        ClearLike();
                        confirmedSpotifyLike = null;
                        track = key;
                        retries = 0;
                        SetArtwork(null);
                        TrackName.Text = string.IsNullOrWhiteSpace(props.Title) ? "Bilinmeyen Şarkı" : props.Title;
                        ArtistName.Text = string.IsNullOrWhiteSpace(props.Artist) ? "Bilinmeyen Sanatçı" : props.Artist;
                        SmallScrollingText.Text = TrackName.Text;
                        SmallArtist.Text = ArtistName.Text;
                        if (!isExpanded) StartScrollingAnimation();
                        SyncTimeline();
                    }
                    if (isExpanded && (changed || likeTarget == null || likeTrack != track)) RefreshLike();
                    if (reloadCover || AlbumArt.Source == null)
                    {
                        var cover = props.Thumbnail;
                        var image = cover == null ? null : await Task.Run(async () =>
                        {
                            using var stream = await cover.OpenReadAsync();
                            if (stream.Size == 0) return null;
                            using var input = stream.AsStreamForRead();
                            var bitmap = new BitmapImage();
                            bitmap.BeginInit();
                            bitmap.CacheOption = BitmapCacheOption.OnLoad;
                            bitmap.DecodePixelWidth = 204;
                            bitmap.StreamSource = input;
                            bitmap.EndInit();
                            bitmap.Freeze();
                            return bitmap;
                        }).WaitAsync(TimeSpan.FromSeconds(5));
                        if (version != revision) continue;
                        reloadCover = false;
                        SetArtwork(image);
                    }
                }
                catch (Exception ex) { Trace.TraceWarning("Medya bilgisi: {0}", ex); }
                if (version == revision) break;
            }
        }
        finally
        {
            refreshing = false;
            if (session != null)
            {
                bool retry = (AlbumArt.Source == null || reloadCover) && retries < 2;
                if (retry) retries++;
                mediaTimer.Interval = TimeSpan.FromSeconds(retry ? 2 : 10);
                mediaTimer.Start();
            }
        }
    }

    private void SetArtwork(BitmapImage? image)
    {
        AlbumArt.Source = SmallAlbumArt.Source = image;
        SmallAlbumArt.Visibility = image == null ? Visibility.Hidden : Visibility.Visible;
        SmallIcon.Visibility = image == null ? Visibility.Visible : Visibility.Hidden;
        var color = Color.FromRgb(158, 202, 255);
        if (image != null)
        {
            // Pick a bright, saturated accent from a small sample of the artwork.
            var sample = new TransformedBitmap(image, new ScaleTransform(8d / image.PixelWidth, 8d / image.PixelHeight));
            var pixels = new FormatConvertedBitmap(sample, PixelFormats.Bgra32, null, 0);
            int stride = pixels.PixelWidth * 4;
            var data = new byte[stride * pixels.PixelHeight];
            pixels.CopyPixels(data, stride, 0);
            int best = 0;
            for (int i = 0; i < data.Length; i += 4)
            {
                int r = data[i + 2], g = data[i + 1], b = data[i];
                int score = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                if (data[i + 3] < 128 || score <= best || r + g + b < 160) continue;
                best = score;
                color = Color.FromRgb((byte)(105 + r * .58), (byte)(105 + g * .58), (byte)(105 + b * .58));
            }
        }
        ProgressFill.Background = new SolidColorBrush(color);
        Tint.Background = new LinearGradientBrush(Color.FromArgb(49, color.R, color.G, color.B), Colors.Transparent, 35);
        UpdateIndicator();
    }

    private void UpdateIndicator()
    {
        SmallWave.Stroke = LargeWave.Stroke = playing ? ProgressFill.Background : Brushes.Gray;
        SmallWave.ToolTip = LargeWave.ToolTip = track == null ? "Medya Yok" : playing ? "Oynatılıyor" : "Duraklatıldı";
        BtnPlayPause.ToolTip = playing ? "Duraklat" : "Oynat";
    }
}
