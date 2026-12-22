using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CursorTutor.Core;

public sealed record Turn(string Question, string Answer);

/// <summary>一張螢幕截圖。</summary>
public sealed record Shot(byte[] Jpeg, int Width, int Height);

public sealed record LlmRequest(string Url, IReadOnlyDictionary<string, string> Headers, string? Body);

public sealed class LlmException(string message) : Exception(message);

/// <summary>每家廠商的格式不一樣，差別都集中在這裡。</summary>
public static class LlmFormat
{
    private const int MaxTokens = 8000;

    private static Dictionary<string, string> Headers(LlmConfig config)
    {
        var headers = new Dictionary<string, string>();
        if (config.Provider == Provider.Claude)
        {
            headers["x-api-key"] = config.Key.Trim();
            headers["anthropic-version"] = "2023-06-01";
        }
        else if (!string.IsNullOrWhiteSpace(config.Key))
        {
            headers["Authorization"] = $"Bearer {config.Key.Trim()}";
        }
        return headers;
    }

    public static LlmRequest Ask(LlmConfig config, IReadOnlyList<Turn> history, string question, Shot? shot)
    {
        var system = Prompt.System(config.Provider, shot?.Width ?? 0, shot?.Height ?? 0);
        var image = shot is null ? null : Convert.ToBase64String(shot.Jpeg);
        return config.Provider == Provider.Claude
            ? new LlmRequest($"{config.Endpoint}/messages", Headers(config), ClaudeBody(config, system, history, question, image).ToJsonString())
            : new LlmRequest($"{config.Endpoint}/chat/completions", Headers(config), OpenAiBody(config, system, history, question, image).ToJsonString());
    }

    private static JsonObject ClaudeBody(LlmConfig config, string system, IReadOnlyList<Turn> history, string question, string? image)
    {
        var content = new JsonArray();
        if (image is not null)
        {
            var source = new JsonObject { ["type"] = "base64", ["media_type"] = "image/jpeg", ["data"] = image };
            content.Add(new JsonObject { ["type"] = "image", ["source"] = source });
        }
        content.Add(new JsonObject { ["type"] = "text", ["text"] = question });
        var messages = Past(history);
        messages.Add(new JsonObject { ["role"] = "user", ["content"] = content });
        return new JsonObject { ["model"] = config.Model.Trim(), ["max_tokens"] = MaxTokens, ["stream"] = true, ["system"] = system, ["messages"] = messages };
    }

    private static JsonObject OpenAiBody(LlmConfig config, string system, IReadOnlyList<Turn> history, string question, string? image)
    {
        var content = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = question });
        if (image is not null) content.Add(new JsonObject { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = $"data:image/jpeg;base64,{image}" } });
        var messages = Past(history);
        messages.Insert(0, new JsonObject { ["role"] = "system", ["content"] = system });
        messages.Add(new JsonObject { ["role"] = "user", ["content"] = content });
        // OpenAI 的新模型只認新的名字，其他相容的服務多半只認舊的。
        var limitName = config.Provider == Provider.Gpt ? "max_completion_tokens" : "max_tokens";
        return new JsonObject { ["model"] = config.Model.Trim(), [limitName] = MaxTokens, ["stream"] = true, ["messages"] = messages };
    }

    private static JsonArray Past(IReadOnlyList<Turn> history)
    {
        var messages = new JsonArray();
        foreach (var turn in history)
        {
            messages.Add(new JsonObject { ["role"] = "user", ["content"] = turn.Question });
            messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = turn.Answer });
        }
        return messages;
    }

    /// <summary>從串流的一行取出文字。不是文字就回傳 null。</summary>
    public static string? TextIn(string line)
    {
        if (!line.StartsWith("data:", StringComparison.Ordinal)) return null;
        var data = line[5..].Trim();
        if (data.Length == 0 || data == "[DONE]" || Read(data) is not { } json) return null;
        if (json["error"] is JsonObject) throw new LlmException(Describe(0, data));
        if (Text(json["type"]) == "content_block_delta")
        {
            return json["delta"] is JsonObject piece && Text(piece["type"]) == "text_delta" ? Text(piece["text"]) : null;
        }
        var delta = (json["choices"] as JsonArray)?.FirstOrDefault()?["delta"] as JsonObject;
        var content = Text(delta?["content"]);
        return string.IsNullOrEmpty(content) ? null : content;
    }

    public static LlmRequest ListModels(LlmConfig config) =>
        new($"{config.Endpoint}/models{(config.Provider == Provider.Claude ? "?limit=100" : "")}", Headers(config), null);

    /// <summary>只留下看得懂圖、能聊天的。</summary>
    public static List<string> Models(string body, Provider provider)
    {
        if (Read(body)?["data"] is not JsonArray list) return [];
        var names = list.Select(item => Text((item as JsonObject)?["id"])).OfType<string>().Select(name => name.StartsWith("models/", StringComparison.Ordinal) ? name[7..] : name);
        const string notForChat = "embed|tts|audio|image|realtime|transcribe|whisper|moderation|dall|sora|codex|instruct|search|aqa|veo|imagen|live|robotics|cyber|daybreak";
        if (provider == Provider.Gpt) names = names.Where(name => name.StartsWith("gpt-", StringComparison.Ordinal) && !Regex.IsMatch(name, notForChat));
        if (provider == Provider.Gemini) names = names.Where(name => name.StartsWith("gemini-", StringComparison.Ordinal) && !Regex.IsMatch(name, notForChat));
        return names.OrderDescending(StringComparer.Ordinal).ToList();
    }

    /// <summary>把錯誤說成人話。</summary>
    public static string Describe(int code, string body)
    {
        var error = Read(body)?["error"] as JsonObject;
        var detail = Text(error?["message"]) ?? "";
        var kind = $"{Text(error?["type"])} {Text(error?["code"])} {detail}".ToLowerInvariant();
        bool Says(params string[] words) => words.Any(word => kind.Contains(word, StringComparison.Ordinal));
        if (code == 401 || Says("authentication", "invalid_api_key", "api key not valid", "valid api key")) return "鑰匙不對或過期了，請重新貼一次。";
        if (code == 402 || Says("quota", "credit", "billing")) return "這個帳號的額度用完了，請到廠商的網站儲值。";
        if (code == 403) return "這把鑰匙沒有權限用這個模型。";
        if (code == 404 || Says("model_not_found")) return "找不到這個模型，請到設定換一個。";
        if (code == 429) return "問得太快了，等一下再試。";
        if (code >= 500 || Says("overloaded")) return "對方的伺服器在忙，等一下再試。";
        return string.IsNullOrWhiteSpace(detail) ? "沒有成功，請再試一次。" : $"沒有成功：{(detail.Length > 120 ? detail[..120] : detail)}";
    }

    private static JsonObject? Read(string text)
    {
        // Gemini 會把錯誤包在一個清單裡。
        try { return JsonNode.Parse(text) switch { JsonObject json => json, JsonArray { Count: > 0 } list => list[0] as JsonObject, _ => null }; }
        catch (JsonException) { return null; }
    }

    private static string? Text(JsonNode? node) => node is JsonValue value ? value.TryGetValue<string>(out var text) ? text : value.ToString() : null;
}
