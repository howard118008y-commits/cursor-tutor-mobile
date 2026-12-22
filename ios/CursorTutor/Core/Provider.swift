import Foundation

/// 可以選的模型廠商。都用使用者自己的鑰匙，費用由他自己的帳號付。
nonisolated enum Provider: String, CaseIterable, Identifiable, Sendable {
    case claude, gpt, gemini, openRouter, custom

    var id: String { rawValue }

    var title: String {
        switch self {
        case .claude: "Claude"
        case .gpt: "GPT"
        case .gemini: "Gemini"
        case .openRouter: "OpenRouter"
        case .custom: "其他"
        }
    }

    var baseURL: String {
        switch self {
        case .claude: "https://api.anthropic.com/v1"
        case .gpt: "https://api.openai.com/v1"
        case .gemini: "https://generativelanguage.googleapis.com/v1beta/openai"
        case .openRouter: "https://openrouter.ai/api/v1"
        case .custom: ""
        }
    }

    var defaultModel: String {
        switch self {
        case .claude: "claude-sonnet-5-6"
        case .gpt: "gpt-6.2-sol"
        case .gemini: "gemini-3.8-flash"
        case .openRouter, .custom: ""
        }
    }

    /// 去哪裡申請鑰匙。
    var keyPage: URL? {
        switch self {
        case .claude: URL(string: "https://platform.claude.com/settings/keys")
        case .gpt: URL(string: "https://platform.openai.com/api-keys")
        case .gemini: URL(string: "https://aistudio.google.com/apikey")
        case .openRouter: URL(string: "https://openrouter.ai/keys")
        case .custom: nil
        }
    }

    /// Gemini 習慣把畫面當成 1000×1000 來標位置，其他模型用圖片的像素。
    var usesThousandGrid: Bool { self == .gemini }
}

nonisolated struct LLMConfig: Equatable, Sendable {
    var provider: Provider
    var baseURL: String
    var key: String
    var model: String

    var endpoint: String {
        var text = baseURL.trimmingCharacters(in: .whitespacesAndNewlines)
        while text.hasSuffix("/") { text.removeLast() }
        return text
    }

    /// 還缺什麼。都好了就是 nil。
    var problem: String? {
        if endpoint.isEmpty { return "請先填網址" }
        if !Self.isSafeAddress(endpoint) { return Self.unsafeMessage }
        if key.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty, provider != .custom { return "請先貼上 \(provider.title) 的鑰匙" }
        if model.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty { return "請先選一個模型" }
        return nil
    }

    static let unsafeMessage = "網址要用 https 開頭。自己家裡的電腦可以用 http。"

    /// 沒加密的 http 只准連自己家裡的網路，鑰匙和畫面才不會在外面被看到。
    static func isSafeAddress(_ address: String) -> Bool {
        guard let parts = URLComponents(string: address), let scheme = parts.scheme?.lowercased(),
              let host = parts.host?.lowercased(), !host.isEmpty, parts.user == nil else { return false }
        if scheme == "https" { return true }
        guard scheme == "http" else { return false }
        if host == "localhost" || host.hasSuffix(".local") { return true }
        let numbers = host.split(separator: ".", omittingEmptySubsequences: false).map { Int($0) }
        guard numbers.count == 4, numbers.allSatisfy({ $0.map((0...255).contains) == true }) else { return false }
        let (first, second) = (numbers[0]!, numbers[1]!)
        return first == 10 || first == 127 || (first == 192 && second == 168) || (first == 172 && (16...31).contains(second))
    }
}
