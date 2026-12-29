package platform.app.riding

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.BiasAlignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.drawscope.DrawScope
import platform.app.looks.DangerSign
import platform.app.looks.Looks
import platform.app.looks.Symbol

private const val FAR_HALF = 0.09f
private const val NEAR_HALF = 0.5f
private const val EDGE = 0.05f
private const val DASHES = 5
private const val DASH_HALF = 0.025f
private const val DASH_LENGTH = 0.55f
private const val LANE_LINE = 0.34f
private const val FAR_SIGN = -0.8f
private const val NEAR_SIGN = 0.3f

@Composable
fun Road(
    facing: Facing?,
    name: String,
) = Box(Modifier.fillMaxSize().clipToBounds()) {
    val isAlarm = facing != null
    val road = if (isAlarm) Looks.colors.onWarn else Looks.colors.main
    val edge = if (isAlarm) Looks.colors.onDeep else Looks.colors.onMainSoft
    val dash = if (isAlarm) Looks.colors.warn else Looks.colors.onDeep

    Canvas(Modifier.fillMaxSize()) {
        drawBand(0f, 1f, edge, 0f, 1f)
        drawBand(0f, 1f - EDGE * 2, road, 0f, 1f)
        repeat(DASHES) {
            val from = (it.toFloat() / DASHES).squared()
            val until = ((it + DASH_LENGTH) / DASHES).squared()
            drawBand(-LANE_LINE, DASH_HALF, dash, from, until)
            drawBand(LANE_LINE, DASH_HALF, dash, from, until)
        }
    }
    facing?.let {
        val down = FAR_SIGN + (NEAR_SIGN - FAR_SIGN) * it.closeness

        DangerSign(
            it.type,
            name,
            Modifier.align(BiasAlignment(0f, down)),
            size = Looks.spaces.vast * (2 + it.closeness),
        )
    }
    Box(
        Modifier
            .align(Alignment.BottomCenter)
            .padding(Looks.spaces.normal)
            .size(Looks.spaces.vast + Looks.spaces.normal)
            .clip(CircleShape)
            .background(if (isAlarm) Looks.colors.warn else Looks.colors.onDeep),
        contentAlignment = Alignment.Center,
    ) {
        Symbol("bike", color = if (isAlarm) Looks.colors.onWarn else Looks.colors.mainDeep, size = Looks.spaces.huge)
    }
}

private fun Float.squared() = this * this

private fun DrawScope.drawBand(
    middle: Float,
    share: Float,
    color: Color,
    from: Float,
    until: Float,
) {
    fun at(
        down: Float,
        side: Int,
    ): Offset {
        val half = size.width * (FAR_HALF + (NEAR_HALF - FAR_HALF) * down)
        return Offset(size.width / 2 + half * (middle + side * share), size.height * down)
    }

    val band =
        Path().apply {
            listOf(at(from, -1), at(from, 1), at(until, 1), at(until, -1)).forEachIndexed { index, (x, y) ->
                if (index == 0) moveTo(x, y) else lineTo(x, y)
            }
            close()
        }
    drawPath(band, color)
}
