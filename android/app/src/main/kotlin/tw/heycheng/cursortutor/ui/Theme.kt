package tw.heycheng.cursortutor.ui

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

private val colors = darkColorScheme(
    primary = Color(0xFF6BA6FF),
    onPrimary = Color(0xFF06203F),
    primaryContainer = Color(0xFF1D4ED8),
    onPrimaryContainer = Color(0xFFFFFFFF),
    secondaryContainer = Color(0xFF26324A),
    onSecondaryContainer = Color(0xFFDCE7FF),
    background = Color(0xFF0E1116),
    onBackground = Color(0xFFECEFF5),
    surface = Color(0xFF0E1116),
    onSurface = Color(0xFFECEFF5),
    surfaceVariant = Color(0xFF1A1F29),
    onSurfaceVariant = Color(0xFFB4BDCC),
    surfaceContainerHighest = Color(0xFF232A36),
    outline = Color(0xFF55607A),
    outlineVariant = Color(0xFF2B3342),
    error = Color(0xFFFF8A80),
    onError = Color(0xFF3B0906),
)

@Composable
fun TutorTheme(content: @Composable () -> Unit) = MaterialTheme(colorScheme = colors, content = content)
