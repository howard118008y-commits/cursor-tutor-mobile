using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using CursorTutor.Screen;

namespace CursorTutor.Views;

/// <summary>浮在所有程式上面，但不會搶走鍵盤的透明視窗。</summary>
internal abstract class FloatingWindow : Window
{
    private const int MouseActivate = 0x21, DoNotActivate = 3;
    private readonly bool letsClicksThrough;

    protected FloatingWindow(bool letsClicksThrough)
    {
        this.letsClicksThrough = letsClicksThrough;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        Topmost = true;
        IsHitTestVisible = !letsClicksThrough;
        FontFamily = Look.Font;
        Title = "游標助教";
    }

    protected nint Handle => new WindowInteropHelper(this).EnsureHandle();

    protected override void OnSourceInitialized(EventArgs details)
    {
        base.OnSourceInitialized(details);
        Native.MakeFloating(Handle, letsClicksThrough);
        // 點了也不要變成作用中的視窗，他正在打字的地方才不會跑掉。
        HwndSource.FromHwnd(Handle)!.AddHook((nint _, int message, nint _, nint _, ref bool handled) =>
        {
            if (message != MouseActivate) return 0;
            handled = true;
            return DoNotActivate;
        });
    }

    /// <summary>照內容的大小，放在螢幕上的某個位置。<paramref name="place"/> 拿到視窗的實際像素大小，回傳左上角。</summary>
    protected void ShowSized(Display display, Func<int, int, (double X, double Y)> place)
    {
        // 先移到那個螢幕，字的大小才會照那個螢幕的顯示比例算。
        if (!IsVisible) Native.Move(Handle, display.Bounds.Left, display.Bounds.Top);
        if (!IsVisible) Show();
        UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this);
        var (x, y) = place((int)Math.Ceiling(ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY));
        Native.Move(Handle, (int)x, (int)y);
    }
}
