package tw.heycheng.cursortutor.data

import android.content.Context
import android.content.SharedPreferences
import androidx.core.content.edit
import tw.heycheng.cursortutor.core.LlmConfig
import tw.heycheng.cursortutor.core.Provider

/** 使用者的設定。每家廠商各記一份，換來換去不用重貼鑰匙。 */
class Settings(context: Context) {
    private val store: SharedPreferences = context.applicationContext.getSharedPreferences("settings", Context.MODE_PRIVATE)
    private val box = SecretBox()

    var provider: Provider
        get() = Provider.entries.firstOrNull { it.name == store.getString("provider", null) } ?: Provider.CLAUDE
        set(value) = store.edit { putString("provider", value.name) }

    /** 說話的速度。1 是正常。 */
    var speechRate: Float
        get() = store.getFloat("speechRate", 1.25f)
        set(value) = store.edit { putFloat("speechRate", value) }

    fun config(provider: Provider = this.provider) = LlmConfig(
        provider = provider,
        baseUrl = if (provider == Provider.CUSTOM) store.getString("baseUrl", "").orEmpty() else provider.baseUrl,
        key = store.getString("key.${provider.name}", null)?.let(box::open).orEmpty(),
        model = store.getString("model.${provider.name}", null) ?: provider.defaultModel,
    )

    fun save(config: LlmConfig) = store.edit {
        if (config.provider == Provider.CUSTOM) putString("baseUrl", config.baseUrl.trim())
        val key = config.key.trim()
        if (key.isEmpty()) remove("key.${config.provider.name}") else putString("key.${config.provider.name}", box.seal(key))
        putString("model.${config.provider.name}", config.model.trim())
    }
}
