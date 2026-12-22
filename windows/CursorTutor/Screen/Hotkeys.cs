using System.Windows.Interop;

namespace CursorTutor.Screen;

/// <summary>一組可以選的快捷鍵。</summary>
public sealed record Shortcut(string Name, uint Modifiers, uint Key)
{
    private const uint Alt = 1, Control = 2, Shift = 4;

    public static readonly IReadOnlyList<Shortcut> ForTalking =
    [
        new("Ctrl + Alt + 空白鍵", Control | Alt, 0x20),
        new("Ctrl + Shift + 空白鍵", Control | Shift, 0x20),
        new("Ctrl + Alt + Q", Control | Alt, 0x51),
        new("F8", 0, 0x77),
    ];

    public static readonly IReadOnlyList<Shortcut> ForTyping =
    [
        new("Ctrl + Alt + Enter", Control | Alt, 0x0D),
        new("Ctrl + Shift + Enter", Control | Shift, 0x0D),
        new("Ctrl + Alt + W", Control | Alt, 0x57),
        new("F9", 0, 0x78),
    ];
}

/// <summary>
/// 不管在哪個程式都能按的快捷鍵。用系統正規的登記方式，只會收到自己的那一組，
/// 不去攔所有的鍵盤和滑鼠，這樣就算我們出錯，電腦也照樣能用。
/// </summary>
internal sealed class Hotkeys : IDisposable
{
    private const int HotKeyMessage = 0x0312;
    private const uint NoRepeat = 0x4000;
    private static readonly nint MessageOnly = -3;

    private readonly HwndSource source = new(new HwndSourceParameters("CursorTutorHotkeys") { ParentWindow = MessageOnly, WindowStyle = 0, Width = 0, Height = 0 });
    private readonly Dictionary<int, Action> actions = [];

    public Hotkeys() => source.AddHook(OnMessage);

    /// <summary>回傳 false 代表這一組已經被別的程式用走了。</summary>
    public bool Set(int id, Shortcut shortcut, Action action)
    {
        Native.UnregisterHotKey(source.Handle, id);
        actions[id] = action;
        return Native.RegisterHotKey(source.Handle, id, shortcut.Modifiers | NoRepeat, shortcut.Key);
    }

    private nint OnMessage(nint window, int message, nint first, nint second, ref bool handled)
    {
        if (message == HotKeyMessage && actions.TryGetValue((int)first, out var action))
        {
            handled = true;
            action();
        }
        return 0;
    }

    public void Dispose()
    {
        foreach (var id in actions.Keys) Native.UnregisterHotKey(source.Handle, id);
        source.Dispose();
    }
}
