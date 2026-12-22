using System.Windows;
using System.Windows.Media;
using CursorTutor.Core;
using CursorTutor.Screen;

namespace CursorTutor.Views;

/// <summary>畫在螢幕上的所有東西：三角形、字幕、圈、可以問的問題。</summary>
internal sealed class Stage
{
    private readonly MarksWindow marks = new();
    private readonly BuddyWindow buddy = new();
    private readonly CaptionWindow caption = new();
    private readonly ChoicesWindow choices = new();
    private Display display = Display.UnderCursor();
    private bool captionAtBottom;
    private string? words;

    /// <summary>接下來都畫在這個螢幕。</summary>
    public void Use(Display newDisplay)
    {
        display = newDisplay;
        captionAtBottom = false;
    }

    public void ShowBuddy(Color color, bool isPulsing = false) => buddy.Follow(display, color, isPulsing);

    public void SetCaption(string? text)
    {
        words = string.IsNullOrWhiteSpace(text) ? null : text.Length > 200 ? text[..200] + "…" : text;
        if (words is null) caption.Hide();
        else caption.Say(words, display, captionAtBottom);
    }

    public void ShowMarks(IReadOnlyList<Mark> list)
    {
        if (list.Count == 0) return;
        // 要圈的東西在最上面時，字幕讓到下面，不要蓋住它。
        captionAtBottom = list.Any(mark => mark switch
        {
            Region region => region.Top < .16,
            Arrow arrow => Math.Min(arrow.FromY, arrow.ToY) < .16,
            _ => false,
        });
        if (words is not null) caption.Say(words, display, captionAtBottom);
        marks.Show(list, display);
        var screen = new Size(display.Bounds.Width / display.Scale, display.Bounds.Height / display.Scale);
        buddy.FlyTo(list[0] is Region first ? MarksWindow.AreaOf(first, screen) : new Rect(((Arrow)list[0]).ToX * screen.Width, ((Arrow)list[0]).ToY * screen.Height, 0, 0));
    }

    public void ShowChoices(IReadOnlyList<string> list, Action<string> onPick)
    {
        if (list.Count > 0) choices.Offer(list, display, captionAtBottom, onPick);
    }

    /// <summary>全部收起來。平常螢幕上什麼都沒有。</summary>
    public void Clear()
    {
        marks.Hide();
        SetCaption(null);
        choices.Hide();
        buddy.Rest();
    }

    public void Close()
    {
        foreach (var window in new Window[] { marks, buddy, caption, choices }) window.Close();
    }
}
