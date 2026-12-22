using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CursorTutor.Data;
using CursorTutor.Screen;
using CursorTutor.Views;
using Forms = System.Windows.Forms;

namespace CursorTutor;

/// <summary>整個程式。平常只在右下角放一個小圖示待命。</summary>
internal sealed class App : Application
{
    private const string Name = "CursorTutor.heycheng", ReleasePage = "https://github.com/howard118008y-commits/cursor-tutor-mobile/releases";
    private const int Talk = 1, Type = 2;
    private readonly Settings settings = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CursorTutor"));
    private Hotkeys? hotkeys;
    private Tutor? tutor;
    private Forms.NotifyIcon? tray;
    private SettingsWindow? settingsWindow;
    private bool hasSaidWhereItLives;

    [STAThread]
    private static void Main(string[] arguments)
    {
        // 只開一份。再點一次圖示，就把原本那份的設定叫出來。
        using var only = new Mutex(initiallyOwned: true, Name, out var isFirst);
        using var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, Name + ".Show");
        if (!isFirst)
        {
            showSettings.Set();
            return;
        }
        AppDomain.CurrentDomain.UnhandledException += (_, crash) => { if (crash.ExceptionObject is Exception error) Log.Write(error); };
        TaskScheduler.UnobservedTaskException += (_, lost) => { Log.Write(lost.Exception); lost.SetObserved(); };
        // 當掉或卡死被 Windows 關掉時，請 Windows 幫忙重開。
        Native.RegisterApplicationRestart("--hidden", 0);

        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, crash) =>
        {
            // 小錯誤記下來就好，不要整個關掉。
            Log.Write(crash.Exception);
            crash.Handled = true;
        };
        app.Startup += (_, _) => app.Begin(isHidden: arguments.Contains("--hidden"));
        ThreadPool.RegisterWaitForSingleObject(showSettings, (_, _) => app.Dispatcher.BeginInvoke(app.OpenSettingsByHand), null, Timeout.Infinite, executeOnlyOnce: false);
        app.Run();
        GC.KeepAlive(only);
    }

    private void Begin(bool isHidden)
    {
        tutor = new Tutor(settings, OpenSettings);
        hotkeys = new Hotkeys();
        var problem = SetHotkeys();
        AddTrayIcon();
        // 第一次打開，或快捷鍵被別的程式用走了，就把設定叫出來。
        if (!isHidden || problem is not null) OpenSettings();
    }

    private string? SetHotkeys()
    {
        var canTalk = hotkeys!.Set(Talk, settings.TalkShortcut, () => tutor!.Talk());
        var canType = hotkeys.Set(Type, settings.TypeShortcut, () => tutor!.Type());
        var taken = new[] { canTalk ? null : settings.TalkShortcut.Name, canType ? null : settings.TypeShortcut.Name }.OfType<string>().ToList();
        return taken.Count == 0 ? null : $"「{string.Join("」和「", taken)}」已經被別的程式用走了，請換一組。";
    }

    private void AddTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("用說的問", null, (_, _) => tutor!.Talk());
        menu.Items.Add("打字問", null, (_, _) => tutor!.Type());
        menu.Items.Add("清掉畫面上的圈", null, (_, _) => tutor!.Stop());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("設定", null, (_, _) => OpenSettingsByHand());
        menu.Items.Add("看有沒有新版", null, (_, _) => Process.Start(new ProcessStartInfo(ReleasePage) { UseShellExecute = true }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("結束游標助教", null, (_, _) => Shutdown());
        using var picture = GetResourceStream(new Uri("/icon.ico", UriKind.Relative)).Stream;
        tray = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(picture, Forms.SystemInformation.SmallIconSize), Text = "游標助教", ContextMenuStrip = menu, Visible = true };
        tray.MouseClick += (_, click) => { if (click.Button == Forms.MouseButtons.Left) OpenSettingsByHand(); };
    }

    /// <summary>使用者自己打開設定時，先把畫面上的圈收乾淨。</summary>
    private void OpenSettingsByHand()
    {
        tutor?.Stop();
        OpenSettings();
    }

    private void OpenSettings()
    {
        if (settingsWindow is null)
        {
            settingsWindow = new SettingsWindow(settings) { OnShortcutsChanged = SetHotkeys, OnTry = () => tutor!.Type() };
            settingsWindow.Closed += (_, _) =>
            {
                settingsWindow = null;
                if (hasSaidWhereItLives) return;
                hasSaidWhereItLives = true;
                tutor?.Tell($"我在右下角待命。按 {settings.TalkShortcut.Name} 直接問我。", 5);
            };
            settingsWindow.CheckShortcuts();
            settingsWindow.Show();
        }
        if (settingsWindow.WindowState == WindowState.Minimized) settingsWindow.WindowState = WindowState.Normal;
        settingsWindow.Activate();
    }

    protected override void OnExit(ExitEventArgs details)
    {
        hotkeys?.Dispose();
        tutor?.Dispose();
        if (tray is not null)
        {
            tray.Visible = false;
            tray.Dispose();
        }
        base.OnExit(details);
    }
}
