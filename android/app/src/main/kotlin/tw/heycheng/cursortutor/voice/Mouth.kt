package tw.heycheng.cursortutor.voice

import android.content.Context
import android.os.Handler
import android.os.Looper
import android.speech.tts.TextToSpeech
import android.speech.tts.UtteranceProgressListener
import java.util.Locale

/** 把回答一句一句唸出來。手機沒有語音時，照字數算時間，字幕一樣會走。 */
class Mouth(context: Context, private val onSentence: (String?) -> Unit) {
    var rate = 1.25f

    private val main = Handler(Looper.getMainLooper())
    private val waiting = ArrayDeque<String>()
    private var isBusy = false
    private var turn = 0
    private var engineState = EngineState.STARTING
    private val engine: TextToSpeech = TextToSpeech(context.applicationContext) { status -> main.post { onEngineReady(status) } }

    private enum class EngineState { STARTING, READY, MISSING }

    val isSpeaking: Boolean get() = isBusy || waiting.isNotEmpty()

    private fun onEngineReady(status: Int) {
        val language = Locale.getDefault()
        val isUsable = status == TextToSpeech.SUCCESS &&
            (engine.setLanguage(language) >= TextToSpeech.LANG_AVAILABLE || engine.setLanguage(Locale.TAIWAN) >= TextToSpeech.LANG_AVAILABLE)
        engineState = if (isUsable) EngineState.READY else EngineState.MISSING
        engine.setOnUtteranceProgressListener(object : UtteranceProgressListener() {
            override fun onStart(id: String?) = Unit
            override fun onDone(id: String?) = finished(id)
            @Deprecated("系統要求要有")
            override fun onError(id: String?) = finished(id)
            override fun onError(id: String?, errorCode: Int) = finished(id)
        })
        sayNext()
    }

    fun say(sentences: List<String>) {
        waiting.addAll(sentences)
        sayNext()
    }

    fun stop() {
        waiting.clear()
        turn += 1
        isBusy = false
        if (engineState == EngineState.READY) engine.stop()
        onSentence(null)
    }

    private fun sayNext() {
        if (isBusy || engineState == EngineState.STARTING) return
        val sentence = waiting.removeFirstOrNull() ?: return onSentence(null)
        isBusy = true
        turn += 1
        val id = turn.toString()
        onSentence(sentence)
        engine.setSpeechRate(rate)
        val didStart = engineState == EngineState.READY && engine.speak(sentence, TextToSpeech.QUEUE_FLUSH, null, id) == TextToSpeech.SUCCESS
        // 唸不出來，或語音程式一直沒回報，也不會卡住。
        val guess = (700 + sentence.length * 220 / rate).toLong()
        main.postDelayed({ finished(id) }, if (didStart) guess * 3 + 4_000 else guess)
    }

    private fun finished(id: String?) {
        main.post {
            if (id != turn.toString() || !isBusy) return@post
            isBusy = false
            sayNext()
        }
    }

    fun close() {
        waiting.clear()
        engine.shutdown()
        main.removeCallbacksAndMessages(null)
    }
}
