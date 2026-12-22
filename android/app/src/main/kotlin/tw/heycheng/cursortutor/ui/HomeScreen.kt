package tw.heycheng.cursortutor.ui

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Slider
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.launch
import tw.heycheng.cursortutor.R
import tw.heycheng.cursortutor.core.LlmClient
import tw.heycheng.cursortutor.core.LlmConfig
import tw.heycheng.cursortutor.core.LlmException
import tw.heycheng.cursortutor.core.Provider
import tw.heycheng.cursortutor.data.Settings
import java.util.Locale

@Composable
fun HomeScreen(
    settings: Settings,
    permissions: Permissions,
    running: StateFlow<Boolean>,
    onOverlay: () -> Unit,
    onMicrophone: () -> Unit,
    onStart: () -> Unit,
    onStop: () -> Unit,
    onOpenPage: (String) -> Unit,
) {
    var config by remember { mutableStateOf<LlmConfig?>(null) }
    val scope = rememberCoroutineScope()
    LaunchedEffect(Unit) { config = settings.config() }
    val isRunning by running.collectAsState()
    fun update(newConfig: LlmConfig) {
        config = newConfig
        settings.save(newConfig)
    }

    Surface(Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
        Column(
            Modifier
                .windowInsetsPadding(WindowInsets.safeDrawing)
                .imePadding()
                .verticalScroll(rememberScrollState())
                .padding(horizontal = 20.dp, vertical = 16.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Column(Modifier.widthIn(max = 560.dp).fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(16.dp)) {
                Header()
                // 第一次要解開存好的鑰匙，會慢一點點。
                config?.let { current ->
                    ModelCard(
                        config = current,
                        onProvider = {
                            settings.provider = it
                            scope.launch { config = settings.config(it) }
                        },
                        onChange = ::update,
                        onOpenPage = onOpenPage,
                    )
                    PermissionCard(permissions, onOverlay, onMicrophone)
                    StartSection(current, permissions, isRunning, onStart, onStop)
                }
                SpeechCard(settings)
                Privacy()
                Spacer(Modifier.height(8.dp))
            }
        }
    }
}

@Composable
private fun Header() = Row(verticalAlignment = Alignment.CenterVertically) {
    Image(painterResource(R.drawable.ic_triangle), contentDescription = null, Modifier.size(40.dp))
    Column(Modifier.padding(start = 12.dp)) {
        Text("游標助教", style = MaterialTheme.typography.headlineSmall, fontWeight = FontWeight.Bold)
        Text("看著你的畫面，直接圈給你看", style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
}

@Composable
private fun Section(title: String, content: @Composable ColumnScope.() -> Unit) = Card(
    Modifier.fillMaxWidth(),
    shape = RoundedCornerShape(20.dp),
    colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceVariant),
) {
    Column(Modifier.padding(18.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Text(title, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold, color = MaterialTheme.colorScheme.onSurface)
        content()
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun ModelCard(config: LlmConfig, onProvider: (Provider) -> Unit, onChange: (LlmConfig) -> Unit, onOpenPage: (String) -> Unit) {
    val client = remember { LlmClient() }
    val scope = rememberCoroutineScope()
    var models by remember(config.provider) { mutableStateOf(emptyList<String>()) }
    var message by remember(config.provider) { mutableStateOf<Pair<Boolean, String>?>(null) }
    var isChecking by remember(config.provider) { mutableStateOf(false) }
    var isListOpen by remember { mutableStateOf(false) }

    Section("1　選一個模型") {
        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            for (provider in Provider.entries) {
                FilterChip(selected = provider == config.provider, onClick = { onProvider(provider) }, label = { Text(provider.title) })
            }
        }
        if (config.provider == Provider.CUSTOM) {
            Text(
                "任何相容 OpenAI 格式的服務都可以，包括你自己電腦上的 Ollama 或 LM Studio。",
                style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            Field("網址", config.baseUrl, "https://…/v1", KeyboardType.Uri) { onChange(config.copy(baseUrl = it)) }
        }
        Field("鑰匙", config.key, config.provider.keyHint, KeyboardType.Password) { onChange(config.copy(key = it)) }
        if (config.provider.keyPage.isNotEmpty() && config.key.isBlank()) {
            TextButton(onClick = { onOpenPage(config.provider.keyPage) }) { Text("還沒有鑰匙？到 ${config.provider.title} 的網站申請") }
        }
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Column(Modifier.weight(1f)) {
                Field("模型", config.model, "按右邊的按鈕選", KeyboardType.Uri) { onChange(config.copy(model = it)) }
                DropdownMenu(expanded = isListOpen, onDismissRequest = { isListOpen = false }, modifier = Modifier.heightIn(max = 360.dp)) {
                    for (name in models) {
                        DropdownMenuItem(text = { Text(name) }, onClick = { isListOpen = false; onChange(config.copy(model = name)) })
                    }
                }
            }
            FilledTonalButton(
                enabled = !isChecking,
                modifier = Modifier.heightIn(min = 48.dp),
                onClick = {
                    isChecking = true
                    message = null
                    scope.launch {
                        try {
                            models = client.models(config)
                            message = true to if (models.isEmpty()) "連上了，但對方沒有給模型清單，請自己打名稱。" else "連上了，有 ${models.size} 個模型可以選。"
                            isListOpen = models.isNotEmpty()
                        } catch (error: LlmException) {
                            message = false to error.message.orEmpty()
                        }
                        isChecking = false
                    }
                },
            ) { Text(if (isChecking) "連線中" else "測試") }
        }
        message?.let { (isGood, text) ->
            Text(text, style = MaterialTheme.typography.bodyMedium, color = if (isGood) MaterialTheme.colorScheme.primary else MaterialTheme.colorScheme.error)
        }
    }
}

@Composable
private fun Field(label: String, value: String, hint: String, type: KeyboardType, onChange: (String) -> Unit) = OutlinedTextField(
    value = value,
    onValueChange = onChange,
    label = { Text(label) },
    placeholder = { Text(hint) },
    singleLine = true,
    visualTransformation = if (type == KeyboardType.Password) PasswordVisualTransformation() else androidx.compose.ui.text.input.VisualTransformation.None,
    keyboardOptions = KeyboardOptions(keyboardType = type, autoCorrectEnabled = false),
    modifier = Modifier.fillMaxWidth().testTag(label),
)

@Composable
private fun PermissionCard(permissions: Permissions, onOverlay: () -> Unit, onMicrophone: () -> Unit) = Section("2　開兩個權限") {
    PermissionRow("顯示在其他程式上", "三角形和圈才能浮在畫面上", permissions.canDraw, onOverlay)
    PermissionRow("麥克風", "用說的問。不開也可以用打字", permissions.canHear, onMicrophone)
}

@Composable
private fun PermissionRow(title: String, reason: String, isGranted: Boolean, onAsk: () -> Unit) = Row(verticalAlignment = Alignment.CenterVertically) {
    Column(Modifier.weight(1f)) {
        Text(title, style = MaterialTheme.typography.bodyLarge, color = MaterialTheme.colorScheme.onSurface)
        Text(reason, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
    if (isGranted) {
        Text("已開", color = MaterialTheme.colorScheme.primary, modifier = Modifier.padding(horizontal = 16.dp))
    } else {
        FilledTonalButton(onClick = onAsk) { Text("去開") }
    }
}

@Composable
private fun StartSection(config: LlmConfig, permissions: Permissions, isRunning: Boolean, onStart: () -> Unit, onStop: () -> Unit) {
    val missing = config.problem ?: if (!permissions.canDraw) "請先開「顯示在其他程式上」" else null
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        if (isRunning) {
            FilledTonalButton(onClick = onStop, modifier = Modifier.fillMaxWidth().height(56.dp)) {
                Text("結束", style = MaterialTheme.typography.titleMedium)
            }
        } else {
            Button(onClick = onStart, enabled = missing == null, modifier = Modifier.fillMaxWidth().height(56.dp)) {
                Text("開始", style = MaterialTheme.typography.titleMedium)
            }
        }
        val hint = when {
            isRunning -> "點畫面上的三角形說話，長按可以打字或結束。"
            missing != null -> missing
            else -> "按下去後，手機會問要不要分享螢幕，選「整個螢幕」。"
        }
        Text(hint, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
}

@Composable
private fun SpeechCard(settings: Settings) {
    var rate by remember { mutableFloatStateOf(settings.speechRate) }
    Section("說話速度　${String.format(Locale.ROOT, "%.2f", rate)}x") {
        Slider(
            value = rate,
            onValueChange = { rate = it },
            onValueChangeFinished = { settings.speechRate = rate },
            valueRange = 0.75f..2f,
            steps = 4,
            modifier = Modifier.semantics { contentDescription = "說話速度" },
        )
    }
}

@Composable
private fun Privacy() = Text(
    "只有你點三角形發問時，才會拍一張當下的畫面，直接傳給你選的模型廠商，不會經過我們。鑰匙加密存在這支手機裡。費用由你自己的帳號付。" +
        "畫面上有密碼、證件或別人的個資時，請先不要問。",
    style = MaterialTheme.typography.bodySmall,
    color = MaterialTheme.colorScheme.onSurfaceVariant,
)
