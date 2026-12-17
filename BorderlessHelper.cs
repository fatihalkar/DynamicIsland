using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DynamicIsland;

public sealed class BorderlessHelper
{
    private const int Style = -16;
    private const int Frame = 0x00C00000 | 0x00080000 | 0x00040000;
    private const uint RefreshFrame = 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly nint overlay;
    private nint modified;
    private uint owner;
    private int removed;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Rect Bounds, Work; public uint Flags; }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll", SetLastError = true)] private static extern int GetWindowLongW(nint window, int index);
    [DllImport("user32.dll", SetLastError = true)] private static extern int SetWindowLongW(nint window, int index, int value);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(
        nint window, nint after, int x, int y, int width, int height, uint flags);

    public BorderlessHelper(Window window)
    {
        overlay = new WindowInteropHelper(window).Handle;
        timer.Tick += CheckFullscreen;
        timer.Start();
    }

    private static bool Fullscreen(nint window)
    {
        if (window == 0 || IsZoomed(window) || !GetWindowRect(window, out var rect)) return false;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(MonitorFromWindow(window, 0), ref info)) return false;
        var screen = info.Bounds;
        return rect.Left <= screen.Left && rect.Top <= screen.Top &&
               rect.Right >= screen.Right && rect.Bottom >= screen.Bottom;
    }

    private void CheckFullscreen(object? sender, EventArgs e)
    {
        var window = GetForegroundWindow();
        if (window == overlay) return;
        bool full = Fullscreen(window);
        if (modified != 0)
        {
            if (modified == window && full) return;
            Restore();
            if (modified != 0) return;
        }
        if (!full) return;
        int style = GetWindowLongW(window, Style);
        if ((style & Frame) == 0) return;
        if (GetWindowThreadProcessId(window, out uint id) == 0 || id == Environment.ProcessId) return;
        try
        {
            using var process = Process.GetProcessById((int)id);
            if (process.ProcessName.ToLowerInvariant() is "explorer" or "dwm" or "taskmgr") return;
            if (!Apply(window, style & ~Frame)) return;
            modified = window;
            owner = id;
            removed = style & Frame;
        }
        catch (Exception ex) { Trace.TraceWarning("Tam ekran denetimi: {0}", ex); }
    }

    private static bool Apply(nint window, int style)
    {
        if (SetWindowLongW(window, Style, style) == 0 && Marshal.GetLastWin32Error() != 0)
        {
            Trace.TraceWarning("Pencere stili değiştirilemedi: {0}", Marshal.GetLastWin32Error());
            return false;
        }
        if (!SetWindowPos(window, 0, 0, 0, 0, 0, RefreshFrame))
            Trace.TraceWarning("Pencere yenilenemedi: {0}", Marshal.GetLastWin32Error());
        return true;
    }

    private void Restore()
    {
        if (modified == 0) return;
        if (GetWindowThreadProcessId(modified, out uint id) != 0 && id == owner)
        {
            int style = GetWindowLongW(modified, Style);
            if (style == 0 && Marshal.GetLastWin32Error() != 0) return;
            if (!Apply(modified, style | removed)) return;
        }
        modified = 0;
    }

    public void Stop()
    {
        timer.Stop();
        timer.Tick -= CheckFullscreen;
        Restore();
    }
}
