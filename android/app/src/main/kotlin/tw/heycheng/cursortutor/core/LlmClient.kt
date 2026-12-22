package tw.heycheng.cursortutor.core

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.flow
import kotlinx.coroutines.flow.flowOn
import kotlinx.coroutines.withContext
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL

/** 連到模型。回答一收到就往外送，不用等全部寫完。 */
class LlmClient {
    fun ask(config: LlmConfig, history: List<Turn>, question: String, shot: Shot?): Flow<String> = flow {
        config.problem?.let { throw LlmException(it) }
        val connection = open(LlmFormat.ask(config, history, question, shot))
        try {
            if (connection.responseCode !in 200..299) throw LlmException(connection.failure())
            connection.inputStream.bufferedReader().useLines { lines ->
                for (line in lines) {
                    currentCoroutineContext().ensureActive()
                    LlmFormat.textIn(line)?.let { emit(it) }
                }
            }
        } catch (error: IOException) {
            throw LlmException("連不上 ${config.provider.title}，請看一下網路。")
        } finally {
            connection.disconnect()
        }
    }.flowOn(Dispatchers.IO)

    /** 順便用來確認鑰匙對不對。 */
    suspend fun models(config: LlmConfig): List<String> = withContext(Dispatchers.IO) {
        if (!LlmConfig.isSafeAddress(config.endpoint)) throw LlmException("網址要用 https 開頭。自己家裡的電腦可以用 http。")
        try {
            val connection = open(LlmFormat.listModels(config))
            try {
                if (connection.responseCode !in 200..299) throw LlmException(connection.failure())
                LlmFormat.models(connection.inputStream.bufferedReader().readText(), config.provider)
            } finally {
                connection.disconnect()
            }
        } catch (error: IOException) {
            throw LlmException("連不上 ${config.provider.title}，請看一下網路。")
        }
    }

    private fun open(request: LlmRequest): HttpURLConnection {
        val connection = URL(request.url).openConnection() as HttpURLConnection
        connection.connectTimeout = 15_000
        connection.readTimeout = 90_000
        // 不跟著轉址走，鑰匙才不會被帶到別的網站。
        connection.instanceFollowRedirects = false
        request.headers.forEach(connection::setRequestProperty)
        if (request.body != null) {
            connection.requestMethod = "POST"
            connection.doOutput = true
            connection.outputStream.use { it.write(request.body.toByteArray()) }
        }
        return connection
    }

    private fun HttpURLConnection.failure(): String =
        LlmFormat.describe(responseCode, errorStream?.bufferedReader()?.use { it.readText() }.orEmpty())
}
