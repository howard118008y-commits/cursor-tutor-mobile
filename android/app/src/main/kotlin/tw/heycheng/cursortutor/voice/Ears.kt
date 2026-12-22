package tw.heycheng.cursortutor.voice

import android.content.Context
import android.content.Intent
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.speech.RecognitionListener
import android.speech.RecognizerIntent
import android.speech.SpeechRecognizer
import java.util.Locale

/** 聽使用者說話。用手機內建的語音辨識，說完停一下就會自己結束。 */
class Ears(private val context: Context) {
    interface Listener {
        fun onHearing(text: String)
        fun onDone(text: String)
        fun onFailed(message: String)
    }

    private var recognizer: SpeechRecognizer? = null
    private val main = Handler(Looper.getMainLooper())

    val isAvailable: Boolean get() = SpeechRecognizer.isRecognitionAvailable(context)

    fun listen(listener: Listener) {
        stop()
        val newRecognizer = SpeechRecognizer.createSpeechRecognizer(context)
        recognizer = newRecognizer
        var heard = ""
        // 有些手機的語音辨識會一直不回報，等太久就自己收尾，不會永遠停在「正在聽」。
        fun giveUpAfter(milliseconds: Long) {
            main.removeCallbacksAndMessages(null)
            main.postDelayed({
                if (recognizer !== newRecognizer) return@postDelayed
                stop()
                if (heard.isBlank()) listener.onFailed(NOTHING_HEARD) else listener.onDone(heard)
            }, milliseconds)
        }
        giveUpAfter(10_000)
        newRecognizer.setRecognitionListener(object : RecognitionListener {
            override fun onPartialResults(results: Bundle?) {
                results.text()?.let { heard = it; listener.onHearing(it); giveUpAfter(4_000) }
            }

            override fun onResults(results: Bundle?) {
                val text = results.text() ?: heard
                stop()
                if (text.isBlank()) listener.onFailed(NOTHING_HEARD) else listener.onDone(text)
            }

            override fun onError(error: Int) {
                if (recognizer !== newRecognizer) return
                stop()
                // 有些手機說完會回報錯誤，但前面其實都聽到了。
                if (heard.isNotBlank()) return listener.onDone(heard)
                listener.onFailed(
                    when (error) {
                        SpeechRecognizer.ERROR_INSUFFICIENT_PERMISSIONS -> "還沒開麥克風權限，請打開 App 按「允許」。"
                        SpeechRecognizer.ERROR_NETWORK, SpeechRecognizer.ERROR_NETWORK_TIMEOUT -> "語音辨識連不上網路。"
                        SpeechRecognizer.ERROR_NO_MATCH, SpeechRecognizer.ERROR_SPEECH_TIMEOUT -> NOTHING_HEARD
                        else -> "這次沒聽清楚，再點一次三角形。"
                    },
                )
            }

            override fun onReadyForSpeech(params: Bundle?) = Unit
            override fun onBeginningOfSpeech() = Unit
            override fun onRmsChanged(rmsdB: Float) = Unit
            override fun onBufferReceived(buffer: ByteArray?) = Unit
            override fun onEndOfSpeech() = Unit
            override fun onEvent(eventType: Int, params: Bundle?) = Unit
        })
        newRecognizer.startListening(
            Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
                .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
                .putExtra(RecognizerIntent.EXTRA_LANGUAGE, Locale.getDefault().toLanguageTag())
                .putExtra(RecognizerIntent.EXTRA_PARTIAL_RESULTS, true),
        )
    }

    /** 他又點了一下，代表說完了。 */
    fun finish() {
        recognizer?.stopListening()
    }

    fun stop() {
        main.removeCallbacksAndMessages(null)
        recognizer?.destroy()
        recognizer = null
    }

    private fun Bundle?.text(): String? =
        this?.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION)?.firstOrNull()?.takeIf(String::isNotBlank)

    private companion object {
        const val NOTHING_HEARD = "沒聽到聲音，再點一次三角形。"
    }
}
