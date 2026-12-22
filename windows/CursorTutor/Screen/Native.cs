using System.Runtime.InteropServices;

namespace CursorTutor.Screen;

/// <summary>Windows 系統本身的功能。</summary>
internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }

    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLong(nint window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern nint SetWindowLong(nint window, int index, nint value);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterApplicationRestart(string arguments, int flags);

    private const int ExtendedStyle = -20;
    private const nint Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
    private const uint DoNotResize = 0x1, DoNotActivate = 0x10, DoNotReorderOwner = 0x200;

    /// <summary>不會搶走鍵盤、不出現在工作列。<paramref name="letsClicksThrough"/> 時，滑鼠點下去會直接點到後面的東西。</summary>
    public static void MakeFloating(nint window, bool letsClicksThrough) =>
        SetWindowLong(window, ExtendedStyle, GetWindowLong(window, ExtendedStyle) | ToolWindow | NoActivate | (letsClicksThrough ? Transparent : 0));

    /// <summary>用螢幕的實際像素放視窗。<paramref name="staysOnTop"/> 時永遠在最上面。</summary>
    public static void Place(nint window, int x, int y, int width, int height, bool staysOnTop = true)
    {
        nint order = staysOnTop ? -1 : 0;
        SetWindowPos(window, order, x, y, width, height, DoNotActivate | DoNotReorderOwner);
        // 換到顯示比例不同的螢幕時，系統會自己改大小，再放一次才會準。
        SetWindowPos(window, order, x, y, width, height, DoNotActivate | DoNotReorderOwner);
    }

    /// <summary>Windows 10 的標題列預設是白的。</summary>
    public static void UseDarkTitleBar(nint window)
    {
        var isDark = 1;
        _ = DwmSetWindowAttribute(window, 20, ref isDark, sizeof(int));
    }

    public static void Move(nint window, int x, int y) => SetWindowPos(window, -1, x, y, 0, 0, DoNotResize | DoNotActivate | DoNotReorderOwner);

    public static (nint Monitor, Rect Bounds, Rect Work, double Scale) MonitorUnderCursor()
    {
        GetCursorPos(out var point);
        var monitor = MonitorFromPoint(point, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfoW(monitor, ref info);
        var scale = GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
        return (monitor, info.Monitor, info.Work, scale);
    }
}
