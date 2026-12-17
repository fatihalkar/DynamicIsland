using System.Diagnostics;
using Interop.UIAutomationClient;
using AutomationElement = Interop.UIAutomationClient.IUIAutomationElement;
using static Interop.UIAutomationClient.UIA_PatternIds;
using static Interop.UIAutomationClient.UIA_PropertyIds;
using static Interop.UIAutomationClient.UIA_ControlTypeIds;
using static Interop.UIAutomationClient.TreeScope;

namespace DynamicIsland;

internal static class SpotifyDesktop
{
    internal enum ActionKind { Unknown, Add, Remove, Manage }
    internal sealed class PlayerUnavailableException : Exception { }
    internal record State(nint Window, bool? Liked);
    private record Player(AutomationElement Button, ActionKind Action);
    private static readonly SemaphoreSlim Writer = new(1);

    internal static ActionKind Classify(string label) => label.Trim() switch
    {
        "Beğenilen Şarkılar çalma listesine ekle" or "Beğenilen Şarkılar'a ekle" or
        "Add to Liked Songs" or "Add to Liked Songs playlist" => ActionKind.Add,
        "Beğenilen Şarkılar çalma listesinden kaldır" or "Beğenilen Şarkılar'dan kaldır" or
        "Remove from Liked Songs" => ActionKind.Remove,
        "Çalma listesine ekle" or "Add to playlist" or "Add to Playlist" => ActionKind.Manage,
        _ => ActionKind.Unknown
    };

    internal static bool Matches(string title, string artist, string[] links)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist) ||
            links.Length < 2 || !Likes.Same(links[0], title)) return false;
        return Likes.Same(links[1], artist) || Likes.Same(string.Join(", ", links.Skip(1)), artist);
    }

    private static nint Window()
    {
        nint window = 0;
        foreach (var p in Process.GetProcessesByName("Spotify"))
        {
            using (p)
            {
                if (p.MainWindowHandle == 0) continue;
                if (window != 0) return 0;
                window = p.MainWindowHandle;
            }
        }
        return window;
    }

    // Keep every pattern, including the playlist menu, on the same non-focusing client.
    private static readonly Lazy<IUIAutomation2> Client = new(() =>
    {
        var client = (IUIAutomation2)new CUIAutomation8();
        client.AutoSetFocus = 0;
        if (client.AutoSetFocus != 0) throw new InvalidOperationException("Otomatik odak kapatılamadı.");
        return client;
    });
    private static IUIAutomation2 UI => Client.Value;
    private static IUIAutomationCondition Type(int type) => UI.CreatePropertyCondition(UIA_ControlTypePropertyId, type);
    private static IUIAutomationCondition Named(params string[] names) => UI.CreateOrConditionFromArray(
        names.Select(n => UI.CreatePropertyCondition(UIA_NamePropertyId, n)).ToArray());

    private static IEnumerable<AutomationElement> Descendants(AutomationElement group, int type)
    {
        var elements = group.FindAll(TreeScope_Descendants, Type(type));
        for (int i = 0; i < elements.Length; i++) yield return elements.GetElement(i);
    }

    // Only search inside the persistent player group. The Spotify home feed contains
    // other songs and playlist buttons with the same labels.
    private static Player? Find(AutomationElement root, string title, string artist)
    {
        var bar = root.FindFirst(TreeScope_Descendants, UI.CreateAndCondition(Type(UIA_GroupControlTypeId),
            Named("Şu anda çalan çubuğu", "Now playing bar", "Now Playing Bar")));
        if (bar == null) return null;
        var group = UI.ControlViewWalker.GetFirstChildElement(bar);
        if (group == null) return null;
        var links = Descendants(group, UIA_HyperlinkControlTypeId).Select(x => x.CurrentName).ToArray();
        if (!Matches(title, artist, links)) return null;
        Player? match = null;
        foreach (AutomationElement button in Descendants(group, UIA_ButtonControlTypeId))
        {
            var action = Classify(button.CurrentName);
            if (action == ActionKind.Unknown || button.CurrentIsEnabled == 0) continue;
            if (match != null) return null;
            match = new(button, action);
        }
        return match;
    }

    internal static ActionKind Inspect(nint window, string title, string artist) =>
        Find(UI.ElementFromHandle(window), title, artist)?.Action ?? ActionKind.Unknown;

    internal static State? Read(string title, string artist, bool? confirmed)
    {
        var window = Window();
        if (window == 0 || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist)) return null;
        return new(window, Inspect(window, title, artist) switch
        {
            ActionKind.Add => false,
            ActionKind.Remove => true,
            _ => confirmed
        });
    }

    private static void Press(AutomationElement button)
    {
        if (button.GetCurrentPattern(UIA_InvokePatternId) is IUIAutomationInvokePattern invoke)
            invoke.Invoke();
        else if (button.GetCurrentPattern(UIA_ExpandCollapsePatternId) is IUIAutomationExpandCollapsePattern expand)
            expand.Expand();
        else throw new InvalidOperationException("Spotify düğmesine erişilemiyor.");
    }

    private static AutomationElement? Menu(AutomationElement root) => root.FindFirst(TreeScope_Descendants,
        UI.CreatePropertyCondition(UIA_AutomationIdPropertyId, "curation-sheet-list"));

    private static IUIAutomationTogglePattern? LikedBox(AutomationElement menu)
    {
        var box = menu.FindFirst(TreeScope_Descendants,
            UI.CreateAndCondition(Type(UIA_CheckBoxControlTypeId), Named("Beğenilen Şarkılar", "Liked Songs")));
        return box?.GetCurrentPattern(UIA_TogglePatternId) as IUIAutomationTogglePattern;
    }

    private static AutomationElement? MenuButton(AutomationElement menu, params string[] names) =>
        UI.ControlViewWalker.GetParentElement(menu)?.FindFirst(TreeScope_Descendants,
            UI.CreateAndCondition(Type(UIA_ButtonControlTypeId), Named(names)));

    internal static bool Desired(bool? previous) => previous != true;

    private static async Task<bool?> ManageAsync(AutomationElement root, Player player,
        string title, string artist, bool desired, CancellationToken token)
    {
        if (Menu(root) != null) return null;
        token.ThrowIfCancellationRequested();
        Press(player.Button);
        bool committed = false;
        try
        {
            for (int i = 0; i < 10; i++)
            {
                await Task.Delay(125, token);
                var menu = Menu(root);
                if (menu == null || LikedBox(menu) is not { } toggle) continue;
                if (toggle.CurrentToggleState == ToggleState.ToggleState_Indeterminate) return null;
                bool liked = toggle.CurrentToggleState == ToggleState.ToggleState_On;
                if (Find(root, title, artist)?.Action != ActionKind.Manage) return null;
                if (liked == desired) return liked;
                token.ThrowIfCancellationRequested();
                toggle.Toggle();
                await Task.Delay(220, token);
                var updated = Menu(root);
                if (updated == null || LikedBox(updated)?.CurrentToggleState !=
                    (desired ? ToggleState.ToggleState_On : ToggleState.ToggleState_Off)) return null;
                var done = MenuButton(updated, "Bitti", "Tamam", "Kaydet", "Done", "Save");
                if (done == null || done.CurrentIsEnabled == 0 || Find(root, title, artist) == null) return null;
                token.ThrowIfCancellationRequested();
                Press(done);
                committed = true;
                break;
            }
        }
        finally
        {
            if (!committed && Menu(root) is { } open && MenuButton(open, "İptal", "Cancel") is { } cancel)
                Press(cancel);
        }
        if (!committed) return null;
        await Task.Delay(400, token);
        var after = Find(root, title, artist);
        if (after == null || Menu(root) != null) return null;
        if (after.Action == ActionKind.Add) return false;
        if (after.Action == ActionKind.Remove) return true;
        // A playlist checkmark can refer to other playlists. Verify this particular box.
        token.ThrowIfCancellationRequested();
        Press(after.Button);
        await Task.Delay(350);
        if (Menu(root) is not { } check) return null;
        try
        {
            return LikedBox(check)?.CurrentToggleState switch
            {
                ToggleState.ToggleState_On => true,
                ToggleState.ToggleState_Off => false,
                _ => null
            };
        }
        finally
        {
            if (MenuButton(check, "İptal", "Cancel") is { } cancel) Press(cancel);
        }
    }

    internal static async Task<bool?> ChangeAsync(State expected, string title, string artist, CancellationToken token)
    {
        await Writer.WaitAsync(token);
        var window = expected.Window;
        try
        {
            if (window == 0 || window != Window()) return null;
            return await ChangeInPlayerAsync(window, title, artist, expected.Liked, token);
        }
        finally
        {
            Writer.Release();
        }
    }

    internal static async Task<bool?> ChangeInPlayerAsync(nint window, string title, string artist,
        bool? previous, CancellationToken token)
    {
        var root = UI.ElementFromHandle(window);
        var desired = Desired(previous);
        // Chromium may expose an older player while minimized. Retry only the
        // read. Never restore the window or send a second click on timeout.
        Player? player = null;
        for (int i = 0; i < 8 && player == null; i++)
        {
            token.ThrowIfCancellationRequested();
            player = Find(root, title, artist);
            if (player == null) await Task.Delay(160, token);
        }
        if (player == null) throw new PlayerUnavailableException();
        if (Menu(root) != null) return null;
        var verified = Find(root, title, artist);
        if (verified == null || verified.Action != player.Action) throw new PlayerUnavailableException();
        player = verified;
        if (player.Action == ActionKind.Manage)
            return await ManageAsync(root, player, title, artist, desired, token);
        bool liked = player.Action == ActionKind.Remove;
        if (liked == desired) return liked;
        token.ThrowIfCancellationRequested();
        if (Classify(player.Button.CurrentName) != player.Action) return null;
        Press(player.Button);
        for (int i = 0; i < 12; i++)
        {
            await Task.Delay(150, token);
            var after = Find(root, title, artist);
            if (after == null || after.Action == player.Action) continue;
            if (after.Action == ActionKind.Manage && desired) return true;
            if (after.Action == ActionKind.Add) return false;
            if (after.Action == ActionKind.Remove) return true;
        }
        return null;
    }
}
