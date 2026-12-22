package tw.heycheng.cursortutor.core

import org.json.JSONArray
import org.json.JSONException
import org.json.JSONObject
import java.util.Base64

data class Turn(val question: String, val answer: String)

/** 一張螢幕截圖。 */
class Shot(val jpeg: ByteArray, val width: Int, val height: Int)

class LlmRequest(val url: String, val headers: Map<String, String>, val body: String?)

/** 每家廠商的格式不一樣，差別都集中在這裡。 */
object LlmFormat {
    private const val MAX_TOKENS = 8000

    private fun headers(config: LlmConfig): Map<String, String> = buildMap {
        put("Content-Type", "application/json")
        when {
            config.provider == Provider.CLAUDE -> {
                put("x-api-key", config.key.trim())
                put("anthropic-version", "2023-06-01")
            }
            config.key.isNotBlank() -> put("Authorization", "Bearer ${config.key.trim()}")
        }
    }

    fun ask(config: LlmConfig, history: List<Turn>, question: String, shot: Shot?): LlmRequest {
        val system = Prompt.system(config.provider, shot?.width ?: 0, shot?.height ?: 0)
        val image = shot?.let { Base64.getEncoder().encodeToString(it.jpeg) }
        return if (config.provider == Provider.CLAUDE) {
            LlmRequest("${config.endpoint}/messages", headers(config), claudeBody(config, system, history, question, image).toString())
        } else {
            LlmRequest("${config.endpoint}/chat/completions", headers(config), openAiBody(config, system, history, question, image).toString())
        }
    }

    private fun claudeBody(config: LlmConfig, system: String, history: List<Turn>, question: String, image: String?): JSONObject {
        val content = JSONArray()
        if (image != null) {
            val source = JSONObject().put("type", "base64").put("media_type", "image/jpeg").put("data", image)
            content.put(JSONObject().put("type", "image").put("source", source))
        }
        content.put(JSONObject().put("type", "text").put("text", question))
        return JSONObject()
            .put("model", config.model.trim())
            .put("max_tokens", MAX_TOKENS)
            .put("stream", true)
            .put("system", system)
            .put("messages", past(history).put(message("user", content)))
    }

    private fun openAiBody(config: LlmConfig, system: String, history: List<Turn>, question: String, image: String?): JSONObject {
        val content = JSONArray().put(JSONObject().put("type", "text").put("text", question))
        if (image != null) {
            content.put(JSONObject().put("type", "image_url").put("image_url", JSONObject().put("url", "data:image/jpeg;base64,$image")))
        }
        val messages = JSONArray().put(message("system", system))
        val past = past(history)
        for (index in 0 until past.length()) messages.put(past.get(index))
        messages.put(message("user", content))
        // OpenAI 的新模型只認新的名字，其他相容的服務多半只認舊的。
        val limitName = if (config.provider == Provider.GPT) "max_completion_tokens" else "max_tokens"
        return JSONObject().put("model", config.model.trim()).put(limitName, MAX_TOKENS).put("stream", true).put("messages", messages)
    }

    private fun past(history: List<Turn>): JSONArray = JSONArray().apply {
        for (turn in history) {
            put(message("user", turn.question))
            put(message("assistant", turn.answer))
        }
    }

    private fun message(role: String, content: Any) = JSONObject().put("role", role).put("content", content)

    /** 從串流的一行取出文字。不是文字就回傳 null。 */
    fun textIn(line: String): String? {
        val data = line.removePrefix("data:").trim()
        if (!line.startsWith("data:") || data.isEmpty() || data == "[DONE]") return null
        val json = parse(data) ?: return null
        json.optJSONObject("error")?.let { throw LlmException(describe(0, data)) }
        if (json.optString("type") == "content_block_delta") {
            return json.optJSONObject("delta")?.takeIf { it.optString("type") == "text_delta" }?.optString("text")
        }
        val delta = json.optJSONArray("choices")?.optJSONObject(0)?.optJSONObject("delta") ?: return null
        return if (delta.isNull("content")) null else delta.optString("content").ifEmpty { null }
    }

    fun listModels(config: LlmConfig): LlmRequest {
        val query = if (config.provider == Provider.CLAUDE) "?limit=100" else ""
        return LlmRequest("${config.endpoint}/models$query", headers(config), null)
    }

    /** 只留下看得懂圖、能聊天的。 */
    fun models(body: String, provider: Provider): List<String> {
        val list = parse(body)?.optJSONArray("data") ?: return emptyList()
        val names = (0 until list.length()).mapNotNull { list.optJSONObject(it)?.optString("id")?.removePrefix("models/") }
        val notForChat = Regex("embed|tts|audio|image|realtime|transcribe|whisper|moderation|dall|sora|codex|instruct|search|aqa|veo|imagen|live|robotics|cyber|daybreak")
        return when (provider) {
            Provider.GPT -> names.filter { it.startsWith("gpt-") && !notForChat.containsMatchIn(it) }
            Provider.GEMINI -> names.filter { it.startsWith("gemini-") && !notForChat.containsMatchIn(it) }
            else -> names
        }.sortedDescending()
    }

    /** 把錯誤說成人話。 */
    fun describe(code: Int, body: String): String {
        val error = parse(body)?.optJSONObject("error")
        val detail = error?.optString("message").orEmpty()
        val kind = "${error?.optString("type")} ${error?.optString("code")} $detail".lowercase()
        return when {
            code == 401 || "authentication" in kind || "invalid_api_key" in kind || "api key not valid" in kind || "valid api key" in kind -> "鑰匙不對或過期了，請重新貼一次。"
            "quota" in kind || "credit" in kind || "billing" in kind || code == 402 -> "這個帳號的額度用完了，請到廠商的網站儲值。"
            code == 403 -> "這把鑰匙沒有權限用這個模型。"
            code == 404 || "model_not_found" in kind -> "找不到這個模型，請到設定換一個。"
            code == 429 -> "問得太快了，等一下再試。"
            code >= 500 || "overloaded" in kind -> "對方的伺服器在忙，等一下再試。"
            detail.isNotBlank() -> "沒有成功：${detail.take(120)}"
            else -> "沒有成功，請再試一次。"
        }
    }

    private fun parse(text: String): JSONObject? = try {
        // Gemini 會把錯誤包在一個清單裡。
        if (text.trimStart().startsWith("[")) JSONArray(text).optJSONObject(0) else JSONObject(text)
    } catch (_: JSONException) {
        null
    }
}

class LlmException(message: String) : Exception(message)
