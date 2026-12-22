using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CursorTutor.Screen;

namespace CursorTutor.Views;

/// <summary>螢幕上方中間的字幕。</summary>
internal sealed class CaptionWindow : FloatingWindow
{
    private readonly TextBlock text = new() { FontSize = 20, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, LineHeight = 30 };

    public CaptionWindow() : base(letsClicksThrough: true)
    {
        SizeToContent = SizeToContent.WidthAndHeight;
        Content = new Border { Background = Look.Panel, CornerRadius = new CornerRadius(18), Padding = new Thickness(22, 11, 22, 12), Child = text };
    }

    public void Say(string words, Display display, bool atBottom)
    {
        text.Text = words;
        text.MaxWidth = Math.Min(900, display.Bounds.Width / display.Scale * .6);
        ShowSized(display, (width, height) => Middle(display, atBottom, width, height));
    }

    public static (double X, double Y) Middle(Display display, bool atBottom, int width, int height) =>
        (display.Work.Left + (display.Work.Width - width) / 2.0, atBottom ? display.Work.Bottom - height - 40 * display.Scale : display.Work.Top + 28 * display.Scale);
}

/// <summary>接下來可以問的問題，點了就問。</summary>
internal sealed class ChoicesWindow : FloatingWindow
{
    private readonly StackPanel row = new() { Orientation = Orientation.Horizontal };

    public ChoicesWindow() : base(letsClicksThrough: false)
    {
        SizeToContent = SizeToContent.WidthAndHeight;
        Content = row;
    }

    public void Offer(IReadOnlyList<string> choices, Display display, bool atBottom, Action<string> onPick)
    {
        row.Children.Clear();
        foreach (var choice in choices)
        {
            var pill = new Border
            {
                Background = Look.Panel, CornerRadius = new CornerRadius(18), Padding = new Thickness(20, 10, 20, 11), Margin = new Thickness(5), Cursor = Cursors.Hand,
                Child = new TextBlock { Text = choice, FontSize = 17, Foreground = Brushes.White },
            };
            pill.MouseEnter += (_, _) => pill.Background = Look.PanelHover;
            pill.MouseLeave += (_, _) => pill.Background = Look.Panel;
            pill.MouseLeftButtonUp += (_, _) => onPick(choice);
            row.Children.Add(pill);
        }
        ShowSized(display, (width, height) => CaptionWindow.Middle(display, atBottom, width, height));
    }
}
