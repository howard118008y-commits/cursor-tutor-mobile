package tw.heycheng.cursortutor.data

import android.content.Context
import android.content.SharedPreferences
import androidx.core.content.edit
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import tw.heycheng.cursortutor.core.LlmConfig
import tw.heycheng.cursortutor.core.Provider
import java.util.concurrent.ConcurrentHashMap

/**
 * 使用者的設定。每家廠商各記一份，換來換去不用重貼鑰匙。
 * 加密和解密有時要好幾百毫秒，都在背景做，畫面才不會卡住。
 */
class Settings private constructor(context: Context) {
    private val store: SharedPreferences by lazy { context.getSharedPreferences("settings", Context.MODE_PRIVATE) }
    private val box = SecretBox()
    private val disk = Dispatchers.IO.limitedParallelism(1)
    private val saving = CoroutineScope(SupervisorJob() + disk)
    private val loaded = ConcurrentHashMap<Provider, LlmConfig>()

    var provider: Provider
        get() = Provider.entries.firstOrNull { it.name == store.getString("provider", null) } ?: Provider.CLAUDE
        set(value) = store.edit { putString("provider", value.name) }

    /** 說話的速度。1 是正常。 */
    var speechRate: Float
        get() = store.getFloat("speechRate", 1.25f)
        set(value) = store.edit { putFloat("speechRate", value) }

    suspend fun config(provider: Provider = this.provider): LlmConfig =
        loaded[provider] ?: withContext(disk) { loaded.getOrPut(provider) { read(provider) } }

    private fun read(provider: Provider) = LlmConfig(
        provider = provider,
        baseUrl = if (provider == Provider.CUSTOM) store.getString("baseUrl", "").orEmpty() else provider.baseUrl,
        key = store.getString("key.${provider.name}", null)?.let(box::open).orEmpty(),
        model = store.getString("model.${provider.name}", null) ?: provider.defaultModel,
    )

    /** 打字時每個字都會存一次，只有最後一次真的寫下去。 */
    fun save(config: LlmConfig) {
        loaded[config.provider] = config
        saving.launch {
            // 後面還有更新的，這一次就不用寫。
            if (loaded[config.provider] === config) write(config)
        }
    }

    private fun write(config: LlmConfig) = store.edit {
        if (config.provider == Provider.CUSTOM) putString("baseUrl", config.baseUrl.trim())
        val key = config.key.trim()
        if (key.isEmpty()) remove("key.${config.provider.name}") else putString("key.${config.provider.name}", box.seal(key))
        putString("model.${config.provider.name}", config.model.trim())
    }

    companion object {
        @Volatile private var shared: Settings? = null

        /** 主畫面和背景服務要用同一份，改了馬上生效。 */
        fun of(context: Context): Settings = shared ?: synchronized(this) { shared ?: Settings(context.applicationContext).also { shared = it } }
    }
}
