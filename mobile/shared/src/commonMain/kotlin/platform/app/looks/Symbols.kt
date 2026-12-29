package platform.app.looks

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.size
import androidx.compose.material3.LocalContentColor
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.rotate
import androidx.compose.ui.graphics.drawscope.scale
import androidx.compose.ui.graphics.drawscope.translate
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Dp
import kotlinx.serialization.Serializable
import platform.app.files.AppFiles
import platform.app.files.tolerantJson

private const val GRID = 24f
private const val LINE = 2f
private const val SIGN_LINE = 2.4f
private const val DIAMOND = 0.72f
private const val DIAMOND_CORNER = 0.11f
private const val DIAMOND_EDGE = 0.045f
private const val INSIDE = 0.4f
private const val QUARTER_TURN = 45f

@Serializable
data class SymbolList(
    val dangers: Map<String, String>,
    val unknownDanger: String,
    val own: Map<String, List<String>>,
    val lucide: Map<String, List<String>>,
) {
    fun lines(name: String): List<String> = own[name] ?: lucide[name] ?: error("No icon is called $name")

    fun danger(type: String): List<String> = lines(dangers[type] ?: unknownDanger)
}

suspend fun AppFiles.readSymbols(): SymbolList = tolerantJson.decodeFromString(read("icons.json"))

internal val LocalSymbols = staticCompositionLocalOf<SymbolList> { error("AppTheme is missing") }

@Composable
fun Symbol(
    name: String,
    modifier: Modifier = Modifier,
    color: Color = LocalContentColor.current,
    size: Dp = Looks.spaces.large,
) {
    val lines = rememberLines(LocalSymbols.current.lines(name))

    Canvas(modifier.size(size)) { drawLines(lines, color, LINE) }
}

@Composable
fun DangerSign(
    type: String,
    name: String,
    modifier: Modifier = Modifier,
    size: Dp = Looks.spaces.vast,
    isQuiet: Boolean = false,
) {
    val lines = rememberLines(LocalSymbols.current.danger(type))
    val back = if (isQuiet) Looks.colors.card else Looks.colors.warn
    val ink = if (isQuiet) Looks.colors.soft else Looks.colors.onWarn

    Canvas(modifier.size(size).semantics { contentDescription = name }) { drawSign(lines, back, ink) }
}

@Composable
private fun rememberLines(lines: List<String>): List<Path> =
    remember(lines) { lines.map { PathParser().parsePathString(it).toPath() } }

private fun DrawScope.drawLines(
    lines: List<Path>,
    color: Color,
    width: Float,
) {
    val stroke = Stroke(width, cap = StrokeCap.Round, join = StrokeJoin.Round)

    scale(size.minDimension / GRID, Offset.Zero) { lines.forEach { drawPath(it, color, style = stroke) } }
}

private fun DrawScope.drawSign(
    lines: List<Path>,
    back: Color,
    ink: Color,
) {
    val whole = size.minDimension
    val side = whole * DIAMOND
    val corner = Offset((size.width - side) / 2, (size.height - side) / 2)
    val round = CornerRadius(whole * DIAMOND_CORNER)

    rotate(QUARTER_TURN) {
        drawRoundRect(back, corner, Size(side, side), round)
        drawRoundRect(ink, corner, Size(side, side), round, Stroke(whole * DIAMOND_EDGE))
    }
    val inside = whole * INSIDE
    translate((size.width - inside) / 2, (size.height - inside) / 2) {
        val stroke = Stroke(SIGN_LINE, cap = StrokeCap.Round, join = StrokeJoin.Round)

        scale(inside / GRID, Offset.Zero) { lines.forEach { drawPath(it, ink, style = stroke) } }
    }
}
