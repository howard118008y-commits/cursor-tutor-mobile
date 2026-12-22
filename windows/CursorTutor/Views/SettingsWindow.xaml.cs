using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CursorTutor.Core;
using CursorTutor.Data;
using CursorTutor.Screen;

namespace CursorTutor.Views;

/// <summary>設定畫面。改了馬上存，不用按儲存。關掉視窗後，程式還在右下角待命。</summary>
public partial class SettingsWindow : Window
{
    private static readonly Brush Good = Look.Frozen(new SolidColorBrush(Color.FromRgb(0x6B, 0xA6, 0xFF))), Bad = Look.Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x80)));
    private readonly Settings settings;
    private readonly DispatcherTimer saving = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private Provider provider;
    private bool isFilling;

    /// <summary>快捷鍵換了。回傳有問題時要顯示的話。</summary>
    public required Func<string?> OnShortcutsChanged { get; init; }

    public required Action OnTry { get; init; }

    public SettingsWindow(Settings settings)
    {
        InitializeComponent();
        this.settings = settings;
        provider = settings.Provider;
        foreach (var item in Provider.All)
        {
            var chip = new RadioButton { Content = item.Title, Style = (Style)FindResource("Chip"), GroupName = "Provider", IsChecked = item == provider };
            chip.Checked += (_, _) => Choose(item);
            Providers.Children.Add(chip);
        }
        Fill();

        saving.Tick += (_, _) => SaveNow();
        Address.TextChanged += (_, _) => SaveSoon();
        Key.PasswordChanged += (_, _) => SaveSoon();
        Model.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => SaveSoon()));
        KeyPage.Click += (_, _) => Process.Start(new ProcessStartInfo(provider.KeyPage) { UseShellExecute = true });
        Test.Click += async (_, _) => await RunTest();
        Try.Click += (_, _) =>
        {
            SaveNow();
            if (settings.Config().Problem is { } problem) Report(problem, isGood: false);
            else OnTry!.Invoke();
        };

        TalkShortcut.ItemsSource = Shortcut.ForTalking;
        TalkShortcut.SelectedItem = settings.TalkShortcut;
        TypeShortcut.ItemsSource = Shortcut.ForTyping;
        TypeShortcut.SelectedItem = settings.TypeShortcut;
        TalkShortcut.SelectionChanged += (_, _) => { settings.TalkShortcut = (Shortcut)TalkShortcut.SelectedItem; CheckShortcuts(); };
        TypeShortcut.SelectionChanged += (_, _) => { settings.TypeShortcut = (Shortcut)TypeShortcut.SelectedItem; CheckShortcuts(); };

        Rate.Value = settings.SpeechRate;
        ShowRate();
        Rate.ValueChanged += (_, _) => { settings.SpeechRate = Rate.Value; ShowRate(); };
        Startup.IsChecked = Settings.OpensAtStartup;
        Startup.Click += (_, _) => Settings.OpensAtStartup = Startup.IsChecked == true;
    }

    protected override void OnSourceInitialized(EventArgs details)
    {
        base.OnSourceInitialized(details);
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        Native.UseDarkTitleBar(handle);
        // 放在滑鼠所在的螢幕中間。小螢幕、顯示比例放大的筆電，視窗不要比螢幕還高。
        var (_, _, work, scale) = Native.MonitorUnderCursor();
        int width = Math.Min((int)(600 * scale), work.Width), height = Math.Min((int)(780 * scale), work.Height);
        Native.Place(handle, work.Left + (work.Width - width) / 2, work.Top + (work.Height - height) / 2, width, height, staysOnTop: false);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs details)
    {
        SaveNow();
        base.OnClosing(details);
    }

    public void CheckShortcuts()
    {
        var problem = OnShortcutsChanged();
        ShortcutProblem.Text = problem ?? "";
        ShortcutProblem.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Choose(Provider item)
    {
        SaveNow();
        provider = settings.Provider = item;
        Fill();
    }

    private void Fill()
    {
        isFilling = true;
        var config = settings.Config(provider);
        AddressArea.Visibility = provider == Provider.Custom ? Visibility.Visible : Visibility.Collapsed;
        Address.Text = config.BaseUrl;
        Key.Password = config.Key;
        KeyPageArea.Visibility = provider.KeyPage.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        KeyPageText.Text = $"還沒有鑰匙？到 {provider.Title} 的網站申請";
        Model.ItemsSource = null;
        Model.Text = config.Model;
        TestResult.Text = "";
        isFilling = false;
    }

    private LlmConfig Typed => new(provider, provider == Provider.Custom ? Address.Text : provider.BaseUrl, Key.Password, Model.Text);

    private void SaveSoon()
    {
        if (isFilling) return;
        saving.Stop();
        saving.Start();
    }

    private void SaveNow()
    {
        saving.Stop();
        settings.SaveConfig(Typed);
    }

    private async Task RunTest()
    {
        SaveNow();
        var asked = Typed;
        Test.IsEnabled = false;
        Report("連線中…", isGood: true);
        try
        {
            var models = await new LlmClient().Models(asked);
            // 等的時候換了別家，舊的結果就不要顯示。
            if (asked.Provider != provider) return;
            var chosen = Model.Text;
            isFilling = true;
            Model.ItemsSource = models;
            Model.Text = chosen;
            isFilling = false;
            Report(models.Count == 0 ? "連上了，但對方沒有給模型清單，請自己打名稱。" : $"連上了，有 {models.Count} 個模型可以選。", isGood: true);
            if (string.IsNullOrWhiteSpace(chosen) && models.Count > 0) Model.IsDropDownOpen = true;
        }
        catch (LlmException error)
        {
            if (asked.Provider == provider) Report(error.Message, isGood: false);
        }
        finally { Test.IsEnabled = true; }
    }

    private void Report(string message, bool isGood)
    {
        TestResult.Text = message;
        TestResult.Foreground = isGood ? Good : Bad;
    }

    private void ShowRate() => RateText.Text = $"說話速度　{Rate.Value:0.00}x";
}
