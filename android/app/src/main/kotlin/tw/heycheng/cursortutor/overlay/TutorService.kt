package tw.heycheng.cursortutor.overlay

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.content.pm.ServiceInfo
import android.content.res.Configuration
import android.media.projection.MediaProjection
import android.media.projection.MediaProjectionManager
import android.os.Build
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import android.view.ContextThemeWrapper
import android.view.WindowManager
import androidx.core.app.NotificationCompat
import androidx.core.app.ServiceCompat
import androidx.core.content.ContextCompat
import androidx.core.content.IntentCompat
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.launch
import tw.heycheng.cursortutor.R
import tw.heycheng.cursortutor.capture.ScreenGrabber
import tw.heycheng.cursortutor.core.AnswerParser
import tw.heycheng.cursortutor.core.LlmClient
import tw.heycheng.cursortutor.core.LlmException
import tw.heycheng.cursortutor.core.Turn
import tw.heycheng.cursortutor.data.Settings
import tw.heycheng.cursortutor.ui.MainActivity
import tw.heycheng.cursortutor.voice.Ears
import tw.heycheng.cursortutor.voice.Mouth

/** 一直在背景待命的助教。點三角形就聽你說話、看螢幕、回答、畫圈。 */
class TutorService : Service(), Overlay.Actions {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)
    private val client = LlmClient()
    private val history = ArrayDeque<Turn>()
    private lateinit var settings: Settings
    private lateinit var ears: Ears
    private lateinit var mouth: Mouth
    private var overlay: Overlay? = null
    private var grabber: ScreenGrabber? = null
    private var answering: Job? = null
    private var clearing: Job? = null
    private var nextQuestions: List<String> = emptyList()
    private var state = Overlay.State.IDLE
        set(value) {
            field = value
            overlay?.setState(value)
        }

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onCreate() {
        super.onCreate()
        settings = Settings.of(this)
        ears = Ears(this)
        mouth = Mouth(this, ::onSentence)
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        when (intent?.action) {
            ACTION_STOP -> stopSelf()
            ACTION_ASK -> intent.getStringExtra(EXTRA_QUESTION)?.let(::onType)
            else -> begin(intent)
        }
        // 系統不能自己重開，因為看螢幕的同意每次都要重新給。
        return START_NOT_STICKY
    }

    private fun begin(intent: Intent?) {
        val permission = intent?.let { IntentCompat.getParcelableExtra(it, EXTRA_PERMISSION, Intent::class.java) } ?: return stopSelf()
        if (overlay != null) return
        startInForeground()
        val manager = getSystemService(MediaProjectionManager::class.java)
        val projection = manager.getMediaProjection(intent.getIntExtra(EXTRA_RESULT, 0), permission) ?: return stopSelf()
        projection.registerCallback(object : MediaProjection.Callback() {
            // 使用者從狀態列按了停止分享，或鎖了螢幕。
            override fun onStop() = stopSelf()
        }, Handler(Looper.getMainLooper()))
        // 浮在別的程式上面的視窗，要用專門的環境才量得到正確的螢幕大小。
        val display = getSystemService(android.hardware.display.DisplayManager::class.java).getDisplay(android.view.Display.DEFAULT_DISPLAY)
        val base = if (Build.VERSION.SDK_INT >= 30) createDisplayContext(display).createWindowContext(WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY, null) else this
        val themed = ContextThemeWrapper(base, R.style.Theme_CursorTutor)
        grabber = ScreenGrabber(themed, projection)
        overlay = Overlay(themed, this)
        running.value = true
        showBriefly("點一下三角形，直接問我")
    }

    private fun startInForeground() {
        val notifications = getSystemService(NotificationManager::class.java)
        notifications.createNotificationChannel(NotificationChannel(CHANNEL, "游標助教正在待命", NotificationManager.IMPORTANCE_LOW))
        val open = PendingIntent.getActivity(this, 0, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val stop = PendingIntent.getService(this, 1, Intent(this, TutorService::class.java).setAction(ACTION_STOP), PendingIntent.FLAG_IMMUTABLE)
        val notification: Notification = NotificationCompat.Builder(this, CHANNEL)
            .setSmallIcon(R.drawable.ic_triangle)
            .setContentTitle("游標助教正在待命")
            .setContentText("點畫面上的三角形就能問。只有你問的時候才會看螢幕。")
            .setContentIntent(open)
            .addAction(0, "結束", stop)
            .setOngoing(true)
            .build()
        val canHear = ContextCompat.checkSelfPermission(this, android.Manifest.permission.RECORD_AUDIO) == PackageManager.PERMISSION_GRANTED
        var type = ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION
        if (Build.VERSION.SDK_INT >= 30 && canHear) type = type or ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE
        ServiceCompat.startForeground(this, 1, notification, type)
    }

    // region 使用者的動作

    override fun onTap() {
        when (state) {
            Overlay.State.IDLE -> listen()
            Overlay.State.LISTENING -> ears.finish()
            Overlay.State.THINKING, Overlay.State.SPEAKING -> stopAnswering()
        }
    }

    /** 正在聽的時候叫出選單，代表他不想用說的了。 */
    override fun onMenu() {
        if (state == Overlay.State.LISTENING) stopAnswering()
    }

    override fun onType(question: String) {
        stopAnswering()
        answer(question)
    }

    override fun onClear() = stopAnswering()

    override fun onQuit() = stopSelf()

    // endregion

    private fun listen() {
        stopAnswering()
        if (!ears.isAvailable) {
            overlay?.showAskBox()
            return
        }
        state = Overlay.State.LISTENING
        overlay?.setCaption("正在聽…")
        ears.listen(object : Ears.Listener {
            override fun onHearing(text: String) {
                overlay?.setCaption(text)
            }

            override fun onDone(text: String) = answer(text)

            override fun onFailed(message: String) {
                state = Overlay.State.IDLE
                showBriefly(message)
            }
        })
    }

    private fun answer(question: String) {
        state = Overlay.State.THINKING
        overlay?.setCaption(question)
        answering = scope.launch {
            try {
                val config = settings.config()
                config.problem?.let { throw LlmException("$it。打開游標助教就能設定。") }
                overlay?.setMarks(emptyList())
                overlay?.setHidden(true)
                val shot = try {
                    grabber?.grab()
                } finally {
                    overlay?.setHidden(false)
                }
                var text = ""
                var spokenLength = 0
                mouth.rate = settings.speechRate
                client.ask(config, history.toList(), question, shot).collect { piece ->
                    text += piece
                    // 說完一句就先唸，不用等全部寫完。
                    val ready = AnswerParser.finishedSentences(text)
                    if (ready.length > spokenLength) {
                        speak(ready.substring(spokenLength))
                        spokenLength = ready.length
                    }
                }
                val grid = config.provider.usesThousandGrid
                val answer = AnswerParser.parse(text, if (grid) 1000 else shot?.width ?: 0, if (grid) 1000 else shot?.height ?: 0)
                overlay?.setMarks(answer.marks)
                nextQuestions = answer.next
                if (answer.spoken.length > spokenLength) speak(answer.spoken.substring(spokenLength))
                if (answer.spoken.isBlank()) throw LlmException("模型沒有回答，再問一次看看。")
                history.addLast(Turn(question, answer.spoken))
                while (history.size > MAX_HISTORY) history.removeFirst()
                if (!mouth.isSpeaking) finishTalking()
            } catch (error: CancellationException) {
                throw error
            } catch (error: LlmException) {
                state = Overlay.State.IDLE
                showBriefly(error.message.orEmpty(), 6_000)
            }
        }
    }

    private fun speak(text: String) {
        val sentences = AnswerParser.sentences(text)
        if (sentences.isEmpty()) return
        state = Overlay.State.SPEAKING
        mouth.say(sentences)
    }

    /** 唸到哪一句，字幕就顯示哪一句。 */
    private fun onSentence(sentence: String?) {
        if (state != Overlay.State.SPEAKING) return
        if (sentence != null) overlay?.setCaption(sentence) else if (answering?.isActive != true) finishTalking()
    }

    private fun finishTalking() {
        state = Overlay.State.IDLE
        overlay?.setCaption(null)
        overlay?.showChoices(nextQuestions)
        nextQuestions = emptyList()
        // 圈多留一下，讓他有時間找到。
        clearing?.cancel()
        clearing = scope.launch {
            delay(12_000)
            overlay?.setMarks(emptyList())
            overlay?.closePopup()
        }
    }

    private fun stopAnswering() {
        clearing?.cancel()
        answering?.cancel()
        answering = null
        nextQuestions = emptyList()
        ears.stop()
        state = Overlay.State.IDLE
        mouth.stop()
        overlay?.closePopup()
        overlay?.setCaption(null)
        overlay?.setMarks(emptyList())
    }

    private fun showBriefly(message: String, milliseconds: Long = 3_500) {
        overlay?.setCaption(message)
        clearing?.cancel()
        clearing = scope.launch {
            delay(milliseconds)
            if (state == Overlay.State.IDLE) overlay?.setCaption(null)
        }
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        // 圈是照舊的方向畫的，轉方向後就不準了。
        overlay?.setMarks(emptyList())
        overlay?.onScreenChanged()
    }

    override fun onDestroy() {
        running.value = false
        scope.cancel()
        ears.stop()
        mouth.close()
        overlay?.close()
        overlay = null
        grabber?.close()
        grabber = null
        super.onDestroy()
    }

    companion object {
        private const val CHANNEL = "tutor"
        private const val MAX_HISTORY = 8
        private const val EXTRA_RESULT = "result"
        private const val EXTRA_PERMISSION = "permission"
        const val EXTRA_QUESTION = "question"
        const val ACTION_STOP = "tw.heycheng.cursortutor.STOP"
        const val ACTION_ASK = "tw.heycheng.cursortutor.ASK"

        private val running = MutableStateFlow(false)
        val isRunning: StateFlow<Boolean> = running

        fun start(context: Context, resultCode: Int, permission: Intent) {
            val intent = Intent(context, TutorService::class.java).putExtra(EXTRA_RESULT, resultCode).putExtra(EXTRA_PERMISSION, permission)
            ContextCompat.startForegroundService(context, intent)
        }

        fun stop(context: Context) {
            context.stopService(Intent(context, TutorService::class.java))
        }
    }
}
