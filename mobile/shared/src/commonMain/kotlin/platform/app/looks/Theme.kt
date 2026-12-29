package platform.app.looks

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.material3.ColorScheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.Density
import kotlinx.serialization.Serializable
import platform.app.files.AppFiles
import platform.app.files.tolerantJson

@Serializable
data class Colors(
    val page: String,
    val card: String,
    val ink: String,
    val soft: String,
    val line: String,
    val main: String,
    val onMain: String,
    val good: String,
    val bad: String,
    val badBack: String,
)

@Serializable
data class Theme(
    val light: Colors,
    val dark: Colors,
)

@Serializable
enum class Look { System, Light, Dark }

@Serializable
enum class TextSize(
    val scale: Float,
) {
    Normal(1f),
    Large(1.25f),
    Larger(1.5f),
    Largest(2f),
}

suspend fun AppFiles.readTheme(): Theme = tolerantJson.decodeFromString(read("theme.json"))

private const val HEX = 16
private const val OPAQUE = 0xFF000000

fun toColor(text: String): Color = Color(text.removePrefix("#").toLong(HEX) or OPAQUE)

fun Colors.toScheme(isDark: Boolean): ColorScheme =
    (if (isDark) darkColorScheme() else lightColorScheme()).copy(
        primary = toColor(main),
        onPrimary = toColor(onMain),
        primaryContainer = toColor(main),
        onPrimaryContainer = toColor(onMain),
        secondaryContainer = toColor(good),
        onSecondaryContainer = toColor(ink),
        background = toColor(page),
        onBackground = toColor(ink),
        surface = toColor(page),
        onSurface = toColor(ink),
        onSurfaceVariant = toColor(soft),
        surfaceContainer = toColor(card),
        surfaceContainerHigh = toColor(card),
        surfaceContainerHighest = toColor(card),
        outline = toColor(soft),
        outlineVariant = toColor(line),
        error = toColor(bad),
        onError = toColor(page),
        errorContainer = toColor(badBack),
        onErrorContainer = toColor(bad),
    )

@Composable
fun Look.isDark(): Boolean =
    when (this) {
        Look.System -> isSystemInDarkTheme()
        Look.Light -> false
        Look.Dark -> true
    }

@Composable
fun AppTheme(
    theme: Theme,
    look: Look,
    textSize: TextSize,
    content: @Composable () -> Unit,
) {
    val isDark = look.isDark()
    val density = LocalDensity.current
    val scaled = Density(density.density, density.fontScale * textSize.scale)

    MaterialTheme(colorScheme = (if (isDark) theme.dark else theme.light).toScheme(isDark)) {
        CompositionLocalProvider(LocalDensity provides scaled, content = content)
    }
}
