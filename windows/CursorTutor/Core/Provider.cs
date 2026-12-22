using System.Globalization;
using System.Text.RegularExpressions;

namespace CursorTutor.Core;

/// <summary>可以選的模型廠商。都用使用者自己的鑰匙，費用由他自己的帳號付。</summary>
public sealed record Provider(string Id, string Title, string BaseUrl, string DefaultModel, string KeyPage, string KeyHint)
{
    public static readonly Provider Claude = new("claude", "Claude", "https://api.anthropic.com/v1", "claude-sonnet-5-6", "https://platform.claude.com/settings/keys", "sk-ant-…");
    public static readonly Provider Gpt = new("gpt", "GPT", "https://api.openai.com/v1", "gpt-6.2-sol", "https://platform.openai.com/api-keys", "sk-…");
    public static readonly Provider Gemini = new("gemini", "Gemini", "https://generativelanguage.googleapis.com/v1beta/openai", "gemini-3.8-flash", "https://aistudio.google.com/apikey", "AIza…");
    public static readonly Provider OpenRouter = new("openrouter", "OpenRouter", "https://openrouter.ai/api/v1", "", "https://openrouter.ai/keys", "sk-or-…");

    /// <summary>任何相容 OpenAI 格式的服務，包括自己電腦上跑的 Ollama、LM Studio。</summary>
    public static readonly Provider Custom = new("custom", "其他", "", "", "", "沒有就留空");

    public static readonly IReadOnlyList<Provider> All = [Claude, Gpt, Gemini, OpenRouter, Custom];

    public static Provider Find(string? id) => All.FirstOrDefault(provider => provider.Id == id) ?? Claude;

    /// <summary>Gemini 習慣把畫面當成 1000×1000 來標位置，其他模型用圖片的像素。</summary>
    public bool UsesThousandGrid => this == Gemini;
}

public sealed record LlmConfig(Provider Provider, string BaseUrl, string Key, string Model)
{
    public const string UnsafeAddress = "網址要用 https 開頭。自己家裡的電腦可以用 http。";

    public string Endpoint => BaseUrl.Trim().TrimEnd('/');

    public string OfflineMessage => Provider == Provider.Custom ? "連不上你填的網址，看一下那台電腦有沒有開。" : $"連不上 {Provider.Title}，看一下網路。";

    /// <summary>還缺什麼。都好了就是 null。</summary>
    public string? Problem =>
        Endpoint.Length == 0 ? "請先填網址"
        : !IsSafeAddress(Endpoint) ? UnsafeAddress
        : string.IsNullOrWhiteSpace(Key) && Provider != Provider.Custom ? $"請先貼上 {Provider.Title} 的鑰匙"
        : string.IsNullOrWhiteSpace(Model) ? "請先選一個模型"
        : null;

    /// <summary>沒加密的 http 只准連自己家裡的網路，鑰匙和畫面才不會在外面被看到。</summary>
    public static bool IsSafeAddress(string address)
    {
        var match = Regex.Match(address, @"^(https?)://(\[[^\]]+\]|[^/:?#@\\\s]+)(:[0-9]+)?([/?#].*)?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success) return false;
        if (match.Groups[1].Value.Equals("https", StringComparison.OrdinalIgnoreCase)) return true;
        var host = match.Groups[2].Value.ToLowerInvariant();
        if (host == "localhost" || host.EndsWith(".local", StringComparison.Ordinal)) return true;
        var parts = host.Split('.');
        if (parts.Length != 4) return false;
        var numbers = new int[4];
        for (var index = 0; index < 4; index++)
        {
            // 開頭有 0 的數字，有些程式會當成八進位，意思會不一樣，直接不收。
            if (!Regex.IsMatch(parts[index], "^(0|[1-9][0-9]{0,2})\\z")) return false;
            numbers[index] = int.Parse(parts[index], CultureInfo.InvariantCulture);
            if (numbers[index] > 255) return false;
        }
        return numbers[0] is 10 or 127 || (numbers[0] == 192 && numbers[1] == 168) || (numbers[0] == 172 && numbers[1] is >= 16 and <= 31);
    }
}
