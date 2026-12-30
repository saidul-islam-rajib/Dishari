package platform.app.looks

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import kotlinx.serialization.KSerializer
import kotlinx.serialization.Serializable
import kotlinx.serialization.descriptors.PrimitiveKind
import kotlinx.serialization.descriptors.PrimitiveSerialDescriptor
import kotlinx.serialization.encoding.Decoder
import kotlinx.serialization.encoding.Encoder
import platform.app.files.AppFiles
import platform.app.files.tolerantJson

private const val HEX = 16
private const val OPAQUE = 0xFF000000
private const val COLOR_BITS = 0xFFFFFF
private const val COLOR_LENGTH = 6

typealias HexColor =
    @Serializable(HexColorSerializer::class)
    Color

typealias Pixels =
    @Serializable(PixelsSerializer::class)
    Dp

object HexColorSerializer : KSerializer<Color> {
    override val descriptor = PrimitiveSerialDescriptor("HexColor", PrimitiveKind.STRING)

    override fun deserialize(decoder: Decoder): Color = toColor(decoder.decodeString())

    override fun serialize(
        encoder: Encoder,
        value: Color,
    ) = encoder.encodeString("#" + (value.toArgb() and COLOR_BITS).toString(HEX).padStart(COLOR_LENGTH, '0'))
}

object PixelsSerializer : KSerializer<Dp> {
    override val descriptor = PrimitiveSerialDescriptor("Pixels", PrimitiveKind.FLOAT)

    override fun deserialize(decoder: Decoder): Dp = decoder.decodeFloat().dp

    override fun serialize(
        encoder: Encoder,
        value: Dp,
    ) = encoder.encodeFloat(value.value)
}

@Serializable
data class Colors(
    val page: HexColor,
    val sunk: HexColor,
    val card: HexColor,
    val ink: HexColor,
    val soft: HexColor,
    val line: HexColor,
    val main: HexColor,
    val onMain: HexColor,
    val mainSoft: HexColor,
    val mainDeep: HexColor,
    val onDeep: HexColor,
    val onMainSoft: HexColor,
    val warn: HexColor,
    val onWarn: HexColor,
    val warnSoft: HexColor,
    val onWarnSoft: HexColor,
    val bad: HexColor,
    val onBad: HexColor,
    val badSoft: HexColor,
    val info: HexColor,
    val onInfo: HexColor,
    val infoSoft: HexColor,
    val mapLand: HexColor,
    val mapRoad: HexColor,
    val mapEdge: HexColor,
    val mapLabel: HexColor,
)

@Serializable
data class BothColors(
    val light: Colors,
    val dark: Colors,
)

@Serializable
data class LetterSize(
    val size: Int,
    val line: Int,
)

@Serializable
data class Sizes(
    val note: LetterSize,
    val text: LetterSize,
    val large: LetterSize,
    val title: LetterSize,
    val heading: LetterSize,
    val headline: LetterSize,
    val number: LetterSize,
    val sign: LetterSize,
    val warning: LetterSize,
)

@Serializable
data class Spaces(
    val hair: Pixels,
    val tiny: Pixels,
    val small: Pixels,
    val medium: Pixels,
    val normal: Pixels,
    val wide: Pixels,
    val large: Pixels,
    val huge: Pixels,
    val vast: Pixels,
)

@Serializable
data class Corners(
    val small: Pixels,
    val medium: Pixels,
    val large: Pixels,
    val round: Pixels,
)

@Serializable
data class Touch(
    val phone: Pixels,
    val large: Pixels,
)

@Serializable
data class LetterFamilies(
    val usual: String,
    val languages: Map<String, String> = emptyMap(),
) {
    fun nameFor(language: String): String = languages[language] ?: usual
}

@Serializable
data class Design(
    val colors: BothColors,
    val letters: LetterFamilies,
    val sizes: Sizes,
    val spaces: Spaces,
    val corners: Corners,
    val touch: Touch,
)

suspend fun AppFiles.readDesign(): Design = tolerantJson.decodeFromString(read("design.json"))

fun toColor(text: String): Color = Color(text.removePrefix("#").toLong(HEX) or OPAQUE)
