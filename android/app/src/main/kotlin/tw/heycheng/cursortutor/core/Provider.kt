package tw.heycheng.cursortutor.core

/** 可以選的模型廠商。都用使用者自己的鑰匙，費用由他自己的帳號付。 */
enum class Provider(
    val title: String,
    val baseUrl: String,
    val defaultModel: String,
    val keyPage: String,
    val keyHint: String,
) {
    CLAUDE("Claude", "https://api.anthropic.com/v1", "claude-sonnet-5-6", "https://platform.claude.com/settings/keys", "sk-ant-…"),
    GPT("GPT", "https://api.openai.com/v1", "gpt-6.2-sol", "https://platform.openai.com/api-keys", "sk-…"),
    GEMINI(
        "Gemini", "https://generativelanguage.googleapis.com/v1beta/openai", "gemini-3.8-flash",
        "https://aistudio.google.com/apikey", "AIza…",
    ),
    OPENROUTER("OpenRouter", "https://openrouter.ai/api/v1", "", "https://openrouter.ai/keys", "sk-or-…"),

    /** 任何相容 OpenAI 格式的服務，包括自己電腦上跑的 Ollama、LM Studio。 */
    CUSTOM("其他", "", "", "", "沒有就留空");

    /** Gemini 習慣把畫面當成 1000×1000 來標位置，其他模型用圖片的像素。 */
    val usesThousandGrid: Boolean get() = this == GEMINI
}

data class LlmConfig(val provider: Provider, val baseUrl: String, val key: String, val model: String) {
    val endpoint: String get() = baseUrl.trim().trimEnd('/')

    val offlineMessage: String
        get() = if (provider == Provider.CUSTOM) "連不上你填的網址，看一下那台電腦有沒有開。" else "連不上 ${provider.title}，看一下網路。"

    /** 還缺什麼。都好了就是 null。 */
    val problem: String?
        get() = when {
            endpoint.isEmpty() -> "請先填網址"
            !isSafeAddress(endpoint) -> "網址要用 https 開頭。自己家裡的電腦可以用 http。"
            key.isBlank() && provider != Provider.CUSTOM -> "請先貼上 ${provider.title} 的鑰匙"
            model.isBlank() -> "請先選一個模型"
            else -> null
        }

    companion object {
        /** 沒加密的 http 只准連自己家裡的網路，鑰匙和畫面才不會在外面被看到。 */
        fun isSafeAddress(address: String): Boolean {
            val match = Regex("^(https?)://(\\[[^]]+]|[^/:?#@]+)(:\\d+)?([/?#].*)?$", RegexOption.IGNORE_CASE).find(address) ?: return false
            if (match.groupValues[1].equals("https", ignoreCase = true)) return true
            val host = match.groupValues[2].lowercase()
            if (host == "localhost" || host.endsWith(".local")) return true
            val parts = host.split(".").map { it.toIntOrNull() ?: return false }
            if (parts.size != 4 || parts.any { it !in 0..255 }) return false
            return parts[0] == 10 || parts[0] == 127 || (parts[0] == 192 && parts[1] == 168) || (parts[0] == 172 && parts[1] in 16..31)
        }
    }
}
