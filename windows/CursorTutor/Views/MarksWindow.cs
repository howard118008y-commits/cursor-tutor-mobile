using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using CursorTutor.Core;
using CursorTutor.Screen;

namespace CursorTutor.Views;

/// <summary>畫在整個螢幕上的圈、框、箭頭。滑鼠點下去會直接點到底下的按鈕。</summary>
internal sealed class MarksWindow : FloatingWindow
{
    private readonly Canvas canvas = new();

    public MarksWindow() : base(letsClicksThrough: true) => Content = canvas;

    public void Show(IReadOnlyList<Mark> marks, Display display)
    {
        canvas.Set(marks, display);
        // 少一個像素，Windows 才不會以為有程式在全螢幕，把工作列和通知藏起來。
        Native.Place(Handle, display.Bounds.Left, display.Bounds.Top, display.Bounds.Width, display.Bounds.Height - 1);
        if (!IsVisible) Show();
        Native.Place(Handle, display.Bounds.Left, display.Bounds.Top, display.Bounds.Width, display.Bounds.Height - 1);
        canvas.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)));
    }

    private sealed class Canvas : FrameworkElement
    {
        private const double Thickness = 4;
        private static readonly Brush Fill = Look.Frozen(new SolidColorBrush(Look.Marking));
        private static readonly Pen Line = MakePen(Fill, Thickness);
        // 底下襯一條暗的，圈在白色的網頁上也看得清楚。
        private static readonly Pen Shade = MakePen(Look.Frozen(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0))), Thickness + 3);
        private IReadOnlyList<Mark> marks = [];
        private Size screen;

        private static Pen MakePen(Brush brush, double thickness) =>
            Look.Frozen(new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round });

        public void Set(IReadOnlyList<Mark> newMarks, Display display)
        {
            marks = newMarks;
            screen = new Size(display.Bounds.Width / display.Scale, display.Bounds.Height / display.Scale);
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawing)
        {
            // 先畫線、再畫字，字才不會被別的圈壓住。
            var targets = marks.Select(mark => (mark, Draw(drawing, mark))).ToList();
            foreach (var (mark, target) in targets)
            {
                // 箭頭的字寫在起點，才不會跟它指的那個圈疊在一起。
                Label(drawing, mark.Label, mark is Arrow arrow ? new Rect(arrow.FromX * screen.Width, arrow.FromY * screen.Height, 0, 0) : target);
            }
        }

        /// <summary>回傳這個記號要標字的範圍。</summary>
        private Rect Draw(DrawingContext drawing, Mark mark)
        {
            if (mark is Region region)
            {
                var area = AreaOf(region, screen);
                var corner = region.IsCircle ? Math.Min(area.Width, area.Height) / 2 : 12;
                drawing.DrawRoundedRectangle(null, Shade, area, corner, corner);
                drawing.DrawRoundedRectangle(null, Line, area, corner, corner);
                return area;
            }
            var arrow = (Arrow)mark;
            Point from = new(arrow.FromX * screen.Width, arrow.FromY * screen.Height), to = new(arrow.ToX * screen.Width, arrow.ToY * screen.Height);
            var angle = Math.Atan2(to.Y - from.Y, to.X - from.X);
            var size = Math.Min(18, (to - from).Length / 2);
            foreach (var pen in new[] { Shade, Line })
            {
                drawing.DrawLine(pen, from, to);
                foreach (var side in new[] { -.5, .5 }) drawing.DrawLine(pen, to, new Point(to.X - size * Math.Cos(angle + side), to.Y - size * Math.Sin(angle + side)));
            }
            return new Rect(to.X - size, to.Y - size, size * 2, size * 2);
        }

        private void Label(DrawingContext drawing, string text, Rect target)
        {
            if (text.Length == 0) return;
            var letters = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Look.Font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 15, Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            double width = letters.Width + 18, height = letters.Height + 8;
            var left = Math.Clamp(target.X + target.Width / 2 - width / 2, 4, Math.Max(4, screen.Width - width - 4));
            // 下面放不下就放上面。
            var top = target.Bottom + 6 + height < screen.Height - 8 ? target.Bottom + 6 : target.Top - height - 6;
            drawing.DrawRoundedRectangle(Fill, null, new Rect(left, top, width, height), height / 2, height / 2);
            drawing.DrawText(letters, new Point(left + 9, top + 4));
        }
    }

    /// <summary>圈實際畫的範圍。稍微畫大一點，不要壓到按鈕上的字。</summary>
    public static Rect AreaOf(Region region, Size screen)
    {
        const double gap = 7, inset = 2;
        double left = Math.Max(region.Left * screen.Width - gap, inset), top = Math.Max(region.Top * screen.Height - gap, inset);
        double right = Math.Min((region.Left + region.Width) * screen.Width + gap, screen.Width - inset), bottom = Math.Min((region.Top + region.Height) * screen.Height + gap, screen.Height - inset);
        return new Rect(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
    }
}
