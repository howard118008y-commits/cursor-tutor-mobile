using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CursorTutor.Core;
using CursorTutor.Screen;
using Microsoft.Win32;

namespace CursorTutor.Data;

/// <summary>使用者的設定。每家廠商各記一份，換來換去不用重貼鑰匙。鑰匙由 Windows 加密，只有這個帳號打得開。</summary>
public sealed class Settings
{
    private sealed class Stored
    {
        public string Provider { get; set; } = "";
        public string BaseUrl { get; set; } = "";
        public Dictionary<string, string> Keys { get; set; } = [];
        public Dictionary<string, string> Models { get; set; } = [];
        public double SpeechRate { get; set; } = 1.25;
        public string TalkShortcut { get; set; } = "";
        public string TypeShortcut { get; set; } = "";
    }

    private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run", StartupName = "CursorTutor";
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly string path;
    private readonly Stored stored;

    public Settings(string folder)
    {
        Directory.CreateDirectory(folder);
        path = Path.Combine(folder, "settings.json");
        stored = Read();
    }

    private Stored Read()
    {
        if (!File.Exists(path)) return new Stored();
        try
        {
            return JsonSerializer.Deserialize<Stored>(File.ReadAllText(path)) ?? new Stored();
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            // 檔案壞了就留一份備份，重新開始，不要整個打不開。
            try { File.Copy(path, path + ".broken", overwrite: true); } catch (IOException) { }
            return new Stored();
        }
    }

    public Provider Provider
    {
        get => Provider.Find(stored.Provider);
        set { stored.Provider = value.Id; Save(); }
    }

    /// <summary>說話的速度。1 是正常。</summary>
    public double SpeechRate
    {
        get => Math.Clamp(stored.SpeechRate, 0.5, 3);
        set { stored.SpeechRate = value; Save(); }
    }

    public Shortcut TalkShortcut
    {
        get => Shortcut.ForTalking.FirstOrDefault(shortcut => shortcut.Name == stored.TalkShortcut) ?? Shortcut.ForTalking[0];
        set { stored.TalkShortcut = value.Name; Save(); }
    }

    public Shortcut TypeShortcut
    {
        get => Shortcut.ForTyping.FirstOrDefault(shortcut => shortcut.Name == stored.TypeShortcut) ?? Shortcut.ForTyping[0];
        set { stored.TypeShortcut = value.Name; Save(); }
    }

    public LlmConfig Config(Provider? provider = null)
    {
        provider ??= Provider;
        return new LlmConfig(provider, provider == Provider.Custom ? stored.BaseUrl : provider.BaseUrl,
            Open(stored.Keys.GetValueOrDefault(provider.Id)), stored.Models.GetValueOrDefault(provider.Id) ?? provider.DefaultModel);
    }

    public void SaveConfig(LlmConfig config)
    {
        if (config.Provider == Provider.Custom) stored.BaseUrl = config.BaseUrl.Trim();
        if (string.IsNullOrWhiteSpace(config.Key)) stored.Keys.Remove(config.Provider.Id);
        else if (Open(stored.Keys.GetValueOrDefault(config.Provider.Id)) != config.Key.Trim()) stored.Keys[config.Provider.Id] = Seal(config.Key.Trim());
        stored.Models[config.Provider.Id] = config.Model.Trim();
        Save();
    }

    private void Save()
    {
        // 先寫到旁邊再換過去，寫到一半斷電也不會壞掉。
        var temporary = path + ".new";
        File.WriteAllText(temporary, JsonSerializer.Serialize(stored, Pretty));
        File.Move(temporary, path, overwrite: true);
    }

    private static string Seal(string text) => Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser));

    private static string Open(string? sealedText)
    {
        if (string.IsNullOrEmpty(sealedText)) return "";
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(sealedText), null, DataProtectionScope.CurrentUser)); }
        catch (Exception error) when (error is CryptographicException or FormatException) { return ""; }
    }

    /// <summary>開機時自己打開。</summary>
    public static bool OpensAtStartup
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupKey);
            return key?.GetValue(StartupName) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(StartupKey);
            if (value) key.SetValue(StartupName, $"\"{Environment.ProcessPath}\" --hidden");
            else key.DeleteValue(StartupName, throwOnMissingValue: false);
        }
    }
}
