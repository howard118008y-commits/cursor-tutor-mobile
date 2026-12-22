using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using CursorTutor.Screen;

namespace CursorTutor.Views;

/// <summary>打字問的框。點到別的地方、按 Esc、或 20 秒沒打字就收起來，不會一直佔著鍵盤。</summary>
internal sealed class AskBox : Window
{
    private readonly TextBox field = new()
    {
        FontSize = 20, Background = Brushes.Transparent, Foreground = Brushes.White, CaretBrush = Brushes.White, BorderThickness = new Thickness(0),
        VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 2000,
    };
    private readonly TextBlock hint = new() { FontSize = 20, Foreground = Look.Faint, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 0, 0), Text = "想問什麼？" };
    private readonly TextBlock note = new() { FontSize = 13, Foreground = Look.Faint, Margin = new Thickness(3, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
    private readonly DispatcherTimer idle = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly Action<string> onAsk;

    public AskBox(Action<string> onAsk)
    {
        this.onAsk = onAsk;
        Title = "游標助教";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        Width = 620;
        SizeToContent = SizeToContent.Height;
        FontFamily = Look.Font;
        System.Windows.Automation.AutomationProperties.SetName(field, "輸入問題");
        var line = new Grid { MinHeight = 34 };
        line.Children.Add(hint);
        line.Children.Add(field);
        var column = new StackPanel();
        column.Children.Add(line);
        column.Children.Add(note);
        Content = new Border { Background = Look.Panel, CornerRadius = new CornerRadius(18), Padding = new Thickness(22, 14, 22, 14), Child = column };

        field.TextChanged += (_, _) =>
        {
            hint.Visibility = field.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            idle.Stop();
            idle.Start();
        };
        // 用輸入法選字時的 Enter 不會到這裡，不會打到一半就送出。
        field.KeyDown += (_, key) =>
        {
            if (key.Key == Key.Escape) Hide();
            if (key.Key != Key.Enter) return;
            key.Handled = true;
            var question = field.Text.Trim();
            if (question.Length == 0) return;
            Hide();
            this.onAsk(question);
        };
        idle.Tick += (_, _) => { if (field.Text.Length == 0) Hide(); };
        Deactivated += (_, _) => Hide();
        IsVisibleChanged += (_, _) => { if (!IsVisible) idle.Stop(); };
        Closing += (_, closing) => { closing.Cancel = true; Hide(); };
    }

    public void Open(Display display, string? message)
    {
        field.Clear();
        note.Text = message ?? "按 Enter 送出，按 Esc 收起來。想用說的，可以按 Windows + H。";
        var handle = new WindowInteropHelper(this).EnsureHandle();
        Native.Move(handle, display.Bounds.Left, display.Bounds.Top);
        Show();
        UpdateLayout();
        var width = ActualWidth * VisualTreeHelper.GetDpi(this).DpiScaleX;
        Native.Move(handle, (int)(display.Work.Left + (display.Work.Width - width) / 2), (int)(display.Work.Top + display.Work.Height * .22));
        Activate();
        Keyboard.Focus(field);
        idle.Start();
    }
}
