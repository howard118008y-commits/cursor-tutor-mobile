using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using CursorTutor.Screen;

namespace CursorTutor.Views;

/// <summary>
/// 小三角形。聽、想、說的時候跟在滑鼠旁邊，要指東西時飛過去。
/// 平常完全收起來，不會一直重畫、拖慢電腦。
/// </summary>
internal sealed class BuddyWindow : FloatingWindow
{
    private const double Side = 64, Radius = 13;
    private readonly DispatcherTimer timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly System.Windows.Shapes.Path shape = new() { Data = Look.Triangle(Side / 2, Side / 2, Radius) };
    private readonly DropShadowEffect glow = new() { BlurRadius = 16, ShadowDepth = 0 };
    private Display display = null!;
    private Point position;
    private (Point From, Point To, DateTime Start)? flight;

    public BuddyWindow() : base(letsClicksThrough: true)
    {
        Width = Height = Side;
        shape.Effect = glow;
        Content = shape;
        timer.Tick += (_, _) => Step();
    }

    /// <summary>跟在滑鼠旁邊。</summary>
    public void Follow(Display newDisplay, Color color, bool isPulsing)
    {
        display = newDisplay;
        shape.Fill = Look.Frozen(new SolidColorBrush(color));
        glow.Color = color;
        shape.BeginAnimation(OpacityProperty, isPulsing ? new DoubleAnimation(1, .4, TimeSpan.FromMilliseconds(600)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever } : null);
        if (flight is not null) return;
        MoveTo(NextToCursor());
        if (!IsVisible) Show();
        MoveTo(NextToCursor());
        timer.Start();
    }

    /// <summary>飛到要指的東西旁邊，停在那裡。</summary>
    public void FlyTo(Rect target)
    {
        // 停在右邊外面一點點，不要壓到圈。
        var goal = new Point(target.Right * display.Scale + display.Bounds.Left + Radius * 1.3 * display.Scale, (target.Top + target.Height / 2 + Radius * .5) * display.Scale + display.Bounds.Top);
        flight = (position, goal, DateTime.UtcNow);
        timer.Start();
    }

    public void Rest()
    {
        timer.Stop();
        flight = null;
        shape.BeginAnimation(OpacityProperty, null);
        Hide();
    }

    private void Step()
    {
        if (flight is not { } trip)
        {
            MoveTo(NextToCursor());
            return;
        }
        var time = Math.Min(1, (DateTime.UtcNow - trip.Start).TotalMilliseconds / 550);
        var progress = 1 - Math.Pow(1 - time, 2);
        var lift = Math.Sin(progress * Math.PI) * 60 * display.Scale;
        MoveTo(new Point(trip.From.X + (trip.To.X - trip.From.X) * progress, trip.From.Y + (trip.To.Y - trip.From.Y) * progress - lift));
        // 到了就停，不用再一直算。
        if (time >= 1) timer.Stop();
    }

    private Point NextToCursor()
    {
        Native.GetCursorPos(out var cursor);
        return new Point(cursor.X + 26 * display.Scale, cursor.Y + 24 * display.Scale);
    }

    private void MoveTo(Point point)
    {
        if (point == position && IsVisible) return;
        position = point;
        var half = Side / 2 * VisualTreeHelper.GetDpi(this).DpiScaleX;
        Native.Move(Handle, (int)(point.X - half), (int)(point.Y - half));
    }
}
