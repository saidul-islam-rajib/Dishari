package platform.app.looks

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.ColorScheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.sp
import kotlinx.serialization.Serializable

@Serializable
enum class Look(
    val icon: String,
) {
    System("smartphone"),
    Light("sun"),
    Dark("moon"),
}

@Serializable
enum class TextSize(
    val scale: Float,
) {
    Normal(1f),
    Large(1.25f),
    Larger(1.5f),
    Largest(2f),
}

data class Letters(
    val note: TextStyle,
    val text: TextStyle,
    val large: TextStyle,
    val title: TextStyle,
    val heading: TextStyle,
    val headline: TextStyle,
    val number: TextStyle,
    val sign: TextStyle,
    val warning: TextStyle,
)

private val LocalDesign = staticCompositionLocalOf<Design> { error("AppTheme is missing") }
private val LocalColors = staticCompositionLocalOf<Colors> { error("AppTheme is missing") }
private val LocalDark = staticCompositionLocalOf { false }
private val LocalLetters = staticCompositionLocalOf<Letters> { error("AppTheme is missing") }

object Looks {
    val isDark: Boolean
        @Composable @ReadOnlyComposable
        get() = LocalDark.current

    val colors: Colors
        @Composable @ReadOnlyComposable
        get() = LocalColors.current

    val letters: Letters
        @Composable @ReadOnlyComposable
        get() = LocalLetters.current

    val spaces: Spaces
        @Composable @ReadOnlyComposable
        get() = LocalDesign.current.spaces

    val corners: Corners
        @Composable @ReadOnlyComposable
        get() = LocalDesign.current.corners

    val touch: Touch
        @Composable @ReadOnlyComposable
        get() = LocalDesign.current.touch
}

fun Colors.toScheme(isDark: Boolean): ColorScheme =
    (if (isDark) darkColorScheme() else lightColorScheme()).copy(
        primary = main,
        onPrimary = onMain,
        primaryContainer = main,
        onPrimaryContainer = onMain,
        secondaryContainer = mainSoft,
        onSecondaryContainer = ink,
        background = page,
        onBackground = ink,
        surface = page,
        onSurface = ink,
        onSurfaceVariant = soft,
        surfaceContainer = card,
        surfaceContainerHigh = card,
        surfaceContainerHighest = sunk,
        outline = soft,
        outlineVariant = line,
        error = bad,
        onError = onBad,
        errorContainer = badSoft,
        onErrorContainer = bad,
    )

private fun LetterSize.toStyle(
    weight: FontWeight,
    family: FontFamily,
) = TextStyle(fontFamily = family, fontSize = size.sp, lineHeight = line.sp, fontWeight = weight)

private fun Sizes.toLetters(family: FontFamily) =
    Letters(
        note = note.toStyle(FontWeight.Normal, family),
        text = text.toStyle(FontWeight.Normal, family),
        large = large.toStyle(FontWeight.Normal, family),
        title = title.toStyle(FontWeight.Bold, family),
        heading = heading.toStyle(FontWeight.Bold, family),
        headline = headline.toStyle(FontWeight.ExtraBold, family),
        number = number.toStyle(FontWeight.ExtraBold, family),
        sign = sign.toStyle(FontWeight.ExtraBold, family),
        warning = warning.toStyle(FontWeight.ExtraBold, family),
    )

private fun Letters.toTypography() =
    Typography(
        headlineLarge = headline,
        headlineMedium = heading,
        headlineSmall = heading,
        titleLarge = title,
        titleMedium = large.copy(fontWeight = FontWeight.Bold),
        titleSmall = text.copy(fontWeight = FontWeight.Bold),
        bodyLarge = large,
        bodyMedium = text,
        bodySmall = note,
        labelLarge = text.copy(fontWeight = FontWeight.Bold),
        labelMedium = note,
        labelSmall = note,
    )

private fun Corners.toShapes() =
    Shapes(
        extraSmall = RoundedCornerShape(small),
        small = RoundedCornerShape(small),
        medium = RoundedCornerShape(medium),
        large = RoundedCornerShape(large),
        extraLarge = RoundedCornerShape(large),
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
    design: Design,
    look: Look,
    textSize: TextSize,
    symbols: SymbolList,
    language: String,
    content: @Composable () -> Unit,
) {
    val isDark = look.isDark()
    val colors = if (isDark) design.colors.dark else design.colors.light
    val letters = design.sizes.toLetters(design.letters.toFamily(language))
    val density = LocalDensity.current
    val scaled = Density(density.density, density.fontScale * textSize.scale)

    CompositionLocalProvider(
        LocalDesign provides design,
        LocalColors provides colors,
        LocalDark provides isDark,
        LocalLetters provides letters,
        LocalSymbols provides symbols,
        LocalDensity provides scaled,
    ) {
        MaterialTheme(colors.toScheme(isDark), design.corners.toShapes(), letters.toTypography(), content)
    }
}
