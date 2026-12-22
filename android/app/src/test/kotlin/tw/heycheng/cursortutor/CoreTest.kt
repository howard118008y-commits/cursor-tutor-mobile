package tw.heycheng.cursortutor

import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import tw.heycheng.cursortutor.core.AnswerParser
import tw.heycheng.cursortutor.core.LlmConfig
import tw.heycheng.cursortutor.core.LlmFormat
import tw.heycheng.cursortutor.core.Mark
import tw.heycheng.cursortutor.core.Prompt
import tw.heycheng.cursortutor.core.Provider
import tw.heycheng.cursortutor.core.Shot
import tw.heycheng.cursortutor.core.Turn

class CoreTest {
    private fun config(provider: Provider, base: String = provider.baseUrl) = LlmConfig(provider, base, "key-123", "model-x")
    private val shot = Shot(byteArrayOf(1, 2, 3), 720, 1568)

    @Test
    fun `把圈和話分開`() {
        val answer = AnswerParser.parse("點這裡。[CIRCLE:72,156.8,144,156.8:設定][NEXT:怎麼關掉|再講一次]", 720, 1568)
        assertEquals("點這裡。", answer.spoken)
        val region = answer.marks.single() as Mark.Region
        assertEquals(0.1f, region.left, 0.001f)
        assertEquals(0.1f, region.top, 0.001f)
        assertEquals(0.2f, region.width, 0.001f)
        assertEquals("設定", region.label)
        assertEquals(listOf("怎麼關掉", "再講一次"), answer.next)
    }

    @Test
    fun `超出畫面的切掉，壞掉的不畫`() {
        val answer = AnswerParser.parse("看[BOX:600,0,500,100:右邊][CIRCLE:a,b,c,d:壞][CIRCLE:900,10,50,50:外面][ARROW:0,0,720,1568:]", 720, 1568)
        assertEquals(2, answer.marks.size)
        val region = answer.marks[0] as Mark.Region
        assertEquals(1f, region.left + region.width, 0.001f)
        assertTrue(answer.marks[1] is Mark.Arrow)
    }

    @Test
    fun `邊收邊唸，不唸到標記`() {
        assertEquals("先點設定。", AnswerParser.finishedSentences("先點設定。再點"))
        assertEquals("先點設定。再點聲音", AnswerParser.speakable("先點設定。再點聲音[CIRC"))
        assertEquals("", AnswerParser.finishedSentences("還沒說完"))
        assertEquals(listOf("先點設定。", "再點聲音！"), AnswerParser.sentences("先點設定。再點聲音！"))
    }

    @Test
    fun `Claude 的格式`() {
        val request = LlmFormat.ask(config(Provider.CLAUDE), listOf(Turn("你好", "嗨")), "這是什麼", shot)
        assertEquals("https://api.anthropic.com/v1/messages", request.url)
        assertEquals("key-123", request.headers["x-api-key"])
        assertNull(request.headers["Authorization"])
        val body = JSONObject(request.body!!)
        assertEquals(3, body.getJSONArray("messages").length())
        assertEquals("AQID", body.getJSONArray("messages").getJSONObject(2).getJSONArray("content").getJSONObject(0).getJSONObject("source").getString("data"))
        assertTrue(body.getString("system").contains("720 x 1568"))
        assertEquals("你", LlmFormat.textIn("""data: {"type":"content_block_delta","delta":{"type":"text_delta","text":"你"}}"""))
        assertNull(LlmFormat.textIn("""data: {"type":"content_block_delta","delta":{"type":"thinking_delta","thinking":"想"}}"""))
        assertNull(LlmFormat.textIn("event: message_stop"))
    }

    @Test
    fun `GPT 和相容服務的格式`() {
        val request = LlmFormat.ask(config(Provider.GPT), emptyList(), "這是什麼", shot)
        assertEquals("https://api.openai.com/v1/chat/completions", request.url)
        assertEquals("Bearer key-123", request.headers["Authorization"])
        val body = JSONObject(request.body!!)
        assertTrue(body.has("max_completion_tokens"))
        assertEquals("system", body.getJSONArray("messages").getJSONObject(0).getString("role"))
        assertTrue(request.body!!.contains("data:image/jpeg;base64,AQID") || request.body!!.contains("data:image\\/jpeg;base64,AQID"))
        assertTrue(JSONObject(LlmFormat.ask(config(Provider.GEMINI), emptyList(), "?", shot).body!!).has("max_tokens"))
        assertEquals("好", LlmFormat.textIn("""data: {"choices":[{"delta":{"content":"好"}}]}"""))
        assertNull(LlmFormat.textIn("""data: {"choices":[{"delta":{"content":null,"role":"assistant"}}]}"""))
        assertNull(LlmFormat.textIn("""data: {"choices":[]}"""))
        assertNull(LlmFormat.textIn("data: [DONE]"))
    }

    @Test
    fun `Gemini 用一千格的座標`() {
        assertTrue(Prompt.system(Provider.GEMINI, 720, 1568).contains("寬 1000"))
        assertFalse(Prompt.system(Provider.GPT, 720, 1568).contains("寬 1000"))
    }

    @Test
    fun `沒加密的網址只能連家裡`() {
        for (good in listOf("https://api.openai.com/v1", "http://192.168.1.5:11434/v1", "http://10.0.2.2:8000", "http://172.20.0.3/v1", "http://localhost:1234", "http://my-mac.local:1234/v1")) {
            assertTrue(good, LlmConfig.isSafeAddress(good))
        }
        for (bad in listOf("http://example.com/v1", "http://8.8.8.8", "ftp://192.168.1.5", "http://192.168.1.5@evil.com", "http://192.168.1.5.evil.com", "192.168.1.5", "http://172.32.0.1", "")) {
            assertFalse(bad, LlmConfig.isSafeAddress(bad))
        }
    }

    @Test
    fun `缺什麼就說什麼`() {
        assertNull(config(Provider.CLAUDE).problem)
        assertEquals("請先貼上 GPT 的鑰匙", config(Provider.GPT).copy(key = " ").problem)
        assertEquals("請先填網址", config(Provider.CUSTOM).problem)
        assertNull(config(Provider.CUSTOM, "http://192.168.0.2:11434/v1").copy(key = "").problem)
        assertEquals("請先選一個模型", config(Provider.OPENROUTER).copy(model = "").problem)
    }

    @Test
    fun `錯誤說成人話`() {
        assertEquals("鑰匙不對或過期了，請重新貼一次。", LlmFormat.describe(401, "{}"))
        assertTrue(LlmFormat.describe(429, """{"error":{"code":"insufficient_quota","message":"x"}}""").contains("額度用完"))
        assertTrue(LlmFormat.describe(429, """{"error":{"type":"rate_limit_error","message":"slow down"}}""").contains("太快"))
        assertTrue(LlmFormat.describe(404, "not json").contains("換一個"))
        assertTrue(LlmFormat.describe(529, "").contains("在忙"))
        assertTrue(LlmFormat.describe(400, """[{"error":{"code":400,"message":"API key not valid. Please pass a valid API key."}}]""").contains("鑰匙不對"))
        assertTrue(LlmFormat.describe(400, "[]").contains("沒有成功"))
    }

    @Test
    fun `模型清單只留能看圖聊天的`() {
        val gpt = """{"data":[{"id":"gpt-6.2-sol"},{"id":"gpt-image-2"},{"id":"text-embedding-3"},{"id":"gpt-6.2-astra"},{"id":"gpt-4o-transcribe"}]}"""
        assertEquals(listOf("gpt-6.2-sol", "gpt-6.2-astra"), LlmFormat.models(gpt, Provider.GPT))
        assertEquals(listOf("gemini-3.8-flash"), LlmFormat.models("""{"data":[{"id":"models/gemini-3.8-flash"},{"id":"models/embedding-001"}]}""", Provider.GEMINI))
        assertEquals(emptyList<String>(), LlmFormat.models("oops", Provider.CUSTOM))
    }
}
