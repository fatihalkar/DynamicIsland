using System.Diagnostics;
using System.Windows.Automation;

namespace DynamicIsland;

internal static class DesktopLikes
{
    // Standalone YouTube Music clients which expose their player through UI Automation.
    internal static (nint Window, bool Liked)? YouTube(string title, string artist,
        nint expected, bool? previous, CancellationToken token)
    {
        var candidates = new List<(nint Window, bool Liked, TogglePattern Button)>();
        foreach (string name in new[] { "YouTube Music", "YouTubeMusic", "ytmdesktop", "Pear", "Pear Desktop" })
        foreach (var process in Process.GetProcessesByName(name))
        {
            using var p = process;
            token.ThrowIfCancellationRequested();
            if (p.MainWindowHandle == 0 || !p.MainWindowTitle.Contains(title, StringComparison.OrdinalIgnoreCase)) continue;
            var root = AutomationElement.FromHandle(p.MainWindowHandle);
            var buttons = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.IsTogglePatternAvailableProperty, true));
            foreach (AutomationElement button in buttons)
            {
                token.ThrowIfCancellationRequested();
                if (button.Current.Name.ToLowerInvariant() is not ("like" or "like this song" or "beğen" or "bu şarkıyı beğen" or "unlike" or "beğeniyi kaldır")) continue;
                var parent = button;
                for (int i = 0; i < 6; i++)
                {
                    parent = TreeWalker.ControlViewWalker.GetParent(parent);
                    if (parent == null || parent.Current.ControlType == ControlType.Document) break;
                    if (!parent.Current.ClassName.Contains("player-bar", StringComparison.OrdinalIgnoreCase)) continue;
                    if (parent.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,title)) == null ||
                        parent.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,artist)) == null) continue;
                    var toggle = (TogglePattern)button.GetCurrentPattern(TogglePattern.Pattern);
                    if (toggle.Current.ToggleState != ToggleState.Indeterminate)
                        candidates.Add((p.MainWindowHandle, toggle.Current.ToggleState == ToggleState.On, toggle));
                    break;
                }
            }
        }
        if (candidates.Count != 1) return null;
        var item = candidates[0];
        if (previous != null)
        {
            if (item.Window != expected || item.Liked != previous) return null;
            token.ThrowIfCancellationRequested();
            item.Button.Toggle();
        }
        return (item.Window, item.Liked);
    }
}
