import CoreGraphics
import Foundation

nonisolated struct Turn: Equatable, Sendable {
    var question: String
    var answer: String
}

/// 要給模型看的圖。
nonisolated struct Shot: Sendable {
    var jpeg: Data
    var size: CGSize
}

nonisolated struct LLMError: LocalizedError, Equatable, Sendable {
    let message: String
    var errorDescription: String? { message }
}

/// 每家廠商的格式不一樣，差別都集中在這裡。
nonisolated enum LLMFormat {
    private static let maximumTokens = 8000

    static func ask(_ config: LLMConfig, history: [Turn], question: String, shot: Shot?) throws -> URLRequest {
        let system = Prompt.system(provider: config.provider, size: shot?.size ?? .zero)
        let image = shot?.jpeg.base64EncodedString()
        let past: [[String: Any]] = history.flatMap {
            [["role": "user", "content": $0.question], ["role": "assistant", "content": $0.answer]]
        }
        var body: [String: Any] = ["model": config.model.trimmingCharacters(in: .whitespacesAndNewlines), "stream": true]
        if config.provider == .claude {
            var content: [[String: Any]] = [["type": "text", "text": question]]
            if let image { content.insert(["type": "image", "source": ["type": "base64", "media_type": "image/jpeg", "data": image]], at: 0) }
            body["max_tokens"] = maximumTokens
            body["system"] = system
            body["messages"] = past + [["role": "user", "content": content]]
        } else {
            var content: [[String: Any]] = [["type": "text", "text": question]]
            if let image { content.append(["type": "image_url", "image_url": ["url": "data:image/jpeg;base64,\(image)"]]) }
            // OpenAI 的新模型只認新的名字，其他相容的服務多半只認舊的。
            body[config.provider == .gpt ? "max_completion_tokens" : "max_tokens"] = maximumTokens
            body["messages"] = [["role": "system", "content": system]] + past + [["role": "user", "content": content]]
        }
        var request = try request(config, path: config.provider == .claude ? "messages" : "chat/completions")
        request.httpMethod = "POST"
        request.httpBody = try JSONSerialization.data(withJSONObject: body, options: .withoutEscapingSlashes)
        return request
    }

    static func listModels(_ config: LLMConfig) throws -> URLRequest {
        try request(config, path: config.provider == .claude ? "models?limit=100" : "models")
    }

    private static func request(_ config: LLMConfig, path: String) throws -> URLRequest {
        guard LLMConfig.isSafeAddress(config.endpoint), let url = URL(string: "\(config.endpoint)/\(path)") else {
            throw LLMError(message: LLMConfig.unsafeMessage)
        }
        var request = URLRequest(url: url, timeoutInterval: 90)
        let key = config.key.trimmingCharacters(in: .whitespacesAndNewlines)
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        if config.provider == .claude {
            request.setValue(key, forHTTPHeaderField: "x-api-key")
            request.setValue("2023-06-01", forHTTPHeaderField: "anthropic-version")
        } else if !key.isEmpty {
            request.setValue("Bearer \(key)", forHTTPHeaderField: "Authorization")
        }
        return request
    }

    /// 從串流的一行取出文字。不是文字就回傳 nil。
    static func text(in line: String) throws -> String? {
        guard line.hasPrefix("data:"), let json = object(String(line.dropFirst(5))) else { return nil }
        if json["error"] is [String: Any] { throw LLMError(message: describe(code: 0, body: String(line.dropFirst(5)))) }
        if json["type"] as? String == "content_block_delta" {
            let delta = json["delta"] as? [String: Any]
            return delta?["type"] as? String == "text_delta" ? delta?["text"] as? String : nil
        }
        let delta = (json["choices"] as? [[String: Any]])?.first?["delta"] as? [String: Any]
        return (delta?["content"] as? String).flatMap { $0.isEmpty ? nil : $0 }
    }

    /// 只留下看得懂圖、能聊天的。
    static func models(in body: String, provider: Provider) -> [String] {
        let names = (object(body)?["data"] as? [[String: Any]] ?? []).compactMap { $0["id"] as? String }
            .map { $0.hasPrefix("models/") ? String($0.dropFirst(7)) : $0 }
        let notForChat = "embed|tts|audio|image|realtime|transcribe|whisper|moderation|dall|sora|codex|instruct|search|aqa|veo|imagen|live|robotics|cyber|daybreak"
        func isForChat(_ name: String) -> Bool { name.range(of: notForChat, options: .regularExpression) == nil }
        switch provider {
        case .gpt: return names.filter { $0.hasPrefix("gpt-") && isForChat($0) }.sorted(by: >)
        case .gemini: return names.filter { $0.hasPrefix("gemini-") && isForChat($0) }.sorted(by: >)
        default: return names.sorted(by: >)
        }
    }

    /// 把錯誤說成人話。
    static func describe(code: Int, body: String) -> String {
        let error = object(body)?["error"] as? [String: Any]
        let detail = error?["message"] as? String ?? ""
        let kind = "\(error?["type"] ?? "") \(error?["code"] ?? "") \(detail)".lowercased()
        func has(_ words: String...) -> Bool { words.contains { kind.contains($0) } }
        if code == 401 || has("authentication", "invalid_api_key", "api key not valid", "valid api key") { return "鑰匙不對或過期了，請重新貼一次。" }
        if code == 402 || has("quota", "credit", "billing") { return "這個帳號的額度用完了，請到廠商的網站儲值。" }
        if code == 403 { return "這把鑰匙沒有權限用這個模型。" }
        if code == 404 || has("model_not_found") { return "找不到這個模型，請到設定換一個。" }
        if code == 429 { return "問得太快了，等一下再試。" }
        if code >= 500 || has("overloaded") { return "對方的伺服器在忙，等一下再試。" }
        return detail.isEmpty ? "沒有成功，請再試一次。" : "沒有成功：\(detail.prefix(120))"
    }

    private static func object(_ text: String) -> [String: Any]? {
        let json = try? JSONSerialization.jsonObject(with: Data(text.utf8))
        // Gemini 會把錯誤包在一個清單裡。
        return json as? [String: Any] ?? (json as? [[String: Any]])?.first
    }
}
