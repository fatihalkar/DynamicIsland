using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Media.Control;

namespace DynamicIsland;

public partial class MainWindow
{
    private readonly DispatcherTimer progressTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly Stopwatch elapsed = new();
    private double position, duration, speed = 1;
    private int shownPosition = -1, shownDuration = -1;
    private bool playing, isAdjustingProgress;
    private int seekId;

    private void ResetProgress()
    {
        seekId++;
        isAdjustingProgress = playing = false;
        if (ProgressBar.IsMouseCaptured) ProgressBar.ReleaseMouseCapture();
        elapsed.Reset();
        position = duration = 0;
        RenderProgress(0);
    }

    private void SyncPlayback()
    {
        if (session == null) return;
        try
        {
            var info = session.GetPlaybackInfo();
            bool active = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            speed = info.PlaybackRate ?? 1;
            if (playing != active)
            {
                playing = active;
                UpdateIndicator();
                PlayPauseIcon.Data = Geometry.Parse(playing ? ICON_PAUSE : ICON_PLAY);
                PlayPauseIcon.Margin = playing ? new Thickness(0) : new Thickness(2, 0, 0, 0);
            }
            SyncTimeline();
        }
        catch (Exception ex) { Trace.TraceWarning("Oynatma durumu: {0}", ex); }
    }

    private void SyncTimeline()
    {
        if (session == null || isAdjustingProgress) return;
        try
        {
            var timeline = session.GetTimelineProperties();
            duration = Math.Max(0, timeline.EndTime.TotalSeconds);
            position = timeline.Position.TotalSeconds;
            if (playing && timeline.LastUpdatedTime > DateTimeOffset.UnixEpoch)
                position += Math.Max(0, (DateTimeOffset.UtcNow - timeline.LastUpdatedTime).TotalSeconds) * speed;
            position = Math.Clamp(position, 0, duration);
            elapsed.Restart();
            RenderProgress(position);
        }
        catch (Exception ex) { Trace.TraceWarning("Zaman çizelgesi: {0}", ex); }
        UpdateTimer();
    }

    private void UpdateTimer() =>
        progressTimer.IsEnabled = playing && isExpanded && duration > 0 && !isAdjustingProgress;

    private void ProgressTick(object? sender, EventArgs e) =>
        RenderProgress(position + elapsed.Elapsed.TotalSeconds * speed);

    private static string FormatTime(int seconds) => $"{seconds / 60}:{seconds % 60:D2}";

    private void RenderProgress(double seconds)
    {
        seconds = Math.Clamp(seconds, 0, duration);
        ProgressFill.Width = duration > 0 ? ProgressBar.ActualWidth * seconds / duration : 0;
        if (shownPosition != (int)seconds)
            CurrentTime.Text = FormatTime(shownPosition = (int)seconds);
        if (shownDuration != (int)duration)
            TotalTime.Text = FormatTime(shownDuration = (int)duration);
    }

    private double Target(MouseEventArgs e) =>
        duration * Math.Clamp(e.GetPosition(ProgressBar).X / Math.Max(1, ProgressBar.ActualWidth), 0, 1);

    private void ProgressBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        e.Handled = true;
        if (duration <= 0 || !ProgressBar.CaptureMouse()) return;
        isAdjustingProgress = true;
        seekId++;
        UpdateTimer();
        RenderProgress(Target(e));
    }

    private void ProgressBar_MouseMove(object sender, MouseEventArgs e)
    {
        if (isAdjustingProgress) RenderProgress(Target(e));
    }

    private void ProgressBar_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (!isAdjustingProgress) return;
        isAdjustingProgress = false;
        SyncTimeline();
    }

    private async void ProgressBar_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!isAdjustingProgress || e.ChangedButton != MouseButton.Left) return;
        e.Handled = true;
        int id = seekId;
        position = Target(e);
        isAdjustingProgress = false;
        ProgressBar.ReleaseMouseCapture();
        RenderProgress(position);
        elapsed.Restart();
        UpdateTimer();
        try
        {
            if (session != null && !await session.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(position).Ticks)
                && id == seekId) SyncTimeline();
        }
        catch (Exception ex)
        {
            Trace.TraceWarning("Konum değiştirme: {0}", ex);
            if (id == seekId) SyncTimeline();
        }
    }
}
