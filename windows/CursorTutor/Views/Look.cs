using System.Windows;
using System.Windows.Media;

namespace CursorTutor.Views;

/// <summary>共用的顏色、字型和三角形。</summary>
internal static class Look
{
    public static readonly Color Brand = Color.FromRgb(0x3B, 0x82, 0xF6), Talking = Color.FromRgb(0x10, 0xB9, 0x81), Marking = Color.FromRgb(0xF5, 0xB6, 0x38);
    public static readonly Brush Panel = Frozen(new SolidColorBrush(Color.FromArgb(240, 0x16, 0x19, 0x1F)));
    public static readonly Brush PanelHover = Frozen(new SolidColorBrush(Color.FromArgb(250, 0x2B, 0x33, 0x42)));
    public static readonly Brush Faint = Frozen(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)));
    public static readonly FontFamily Font = new("Segoe UI, Microsoft JhengHei UI");

    public static T Frozen<T>(T item) where T : Freezable
    {
        item.Freeze();
        return item;
    }

    /// <summary>像滑鼠游標一樣，尖端朝左上。</summary>
    public static Geometry Triangle(double x, double y, double radius)
    {
        var shape = new StreamGeometry();
        using (var pen = shape.Open())
        {
            pen.BeginFigure(new Point(x - radius * .72, y - radius * .72), isFilled: true, isClosed: true);
            pen.PolyLineTo([new Point(x + radius * .86, y - radius * .06), new Point(x + radius * .08, y + radius * .12), new Point(x - radius * .1, y + radius * .9)], isStroked: true, isSmoothJoin: true);
        }
        return Frozen(shape);
    }
}
