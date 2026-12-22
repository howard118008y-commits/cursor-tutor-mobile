package tw.heycheng.cursortutor

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import tw.heycheng.cursortutor.core.LlmConfig
import tw.heycheng.cursortutor.core.Provider
import tw.heycheng.cursortutor.data.Settings
import tw.heycheng.cursortutor.overlay.TutorService

/** 自動測試用，正式版沒有。 */
class DebugReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        intent.getStringExtra("base")?.let { base ->
            val settings = Settings.of(context)
            settings.provider = Provider.CUSTOM
            settings.save(LlmConfig(Provider.CUSTOM, base, "test-key", "test-model"))
        }
        intent.getStringExtra("ask")?.let { question ->
            if (!TutorService.isRunning.value) return
            context.startService(Intent(context, TutorService::class.java).setAction(TutorService.ACTION_ASK).putExtra(TutorService.EXTRA_QUESTION, question))
        }
    }
}
