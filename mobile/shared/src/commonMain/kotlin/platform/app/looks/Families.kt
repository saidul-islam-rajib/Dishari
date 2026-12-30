package platform.app.looks

import androidx.compose.runtime.Composable
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import org.jetbrains.compose.resources.Font
import org.jetbrains.compose.resources.FontResource
import platform.app.resources.Res
import platform.app.resources.barlow_bold
import platform.app.resources.barlow_extrabold
import platform.app.resources.barlow_regular
import platform.app.resources.barlow_semibold
import platform.app.resources.hind_siliguri_bold
import platform.app.resources.hind_siliguri_regular
import platform.app.resources.hind_siliguri_semibold

internal val families: Map<String, Map<FontWeight, FontResource>> =
    mapOf(
        "Barlow" to
            mapOf(
                FontWeight.Normal to Res.font.barlow_regular,
                FontWeight.SemiBold to Res.font.barlow_semibold,
                FontWeight.Bold to Res.font.barlow_bold,
                FontWeight.ExtraBold to Res.font.barlow_extrabold,
            ),
        "Hind Siliguri" to
            mapOf(
                FontWeight.Normal to Res.font.hind_siliguri_regular,
                FontWeight.SemiBold to Res.font.hind_siliguri_semibold,
                FontWeight.Bold to Res.font.hind_siliguri_bold,
            ),
    )

@Composable
internal fun LetterFamilies.toFamily(language: String): FontFamily {
    val files = families[nameFor(language)].orEmpty()
    val fonts = files.map { (weight, file) -> Font(file, weight) }

    return if (fonts.isEmpty()) FontFamily.Default else FontFamily(fonts)
}
