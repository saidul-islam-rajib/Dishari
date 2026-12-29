package platform.app.maps

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.detectTransformGestures
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.input.pointer.pointerInput
import platform.app.looks.Looks
import kotlin.math.PI
import kotlin.math.atan
import kotlin.math.floor
import kotlin.math.ln
import kotlin.math.log2
import kotlin.math.pow
import kotlin.math.sinh
import kotlin.math.tan

object Mercator {
    private const val TILE = 256.0
    private const val HALF_TURN = 180.0

    fun size(zoom: Double): Double = TILE * 2.0.pow(zoom)

    fun x(
        longitude: Double,
        zoom: Double,
    ): Double = (longitude + HALF_TURN) / (2 * HALF_TURN) * size(zoom)

    fun y(
        latitude: Double,
        zoom: Double,
    ): Double {
        val angle = latitude * PI / HALF_TURN
        return (1 - ln(tan(angle) + 1 / kotlin.math.cos(angle)) / PI) / 2 * size(zoom)
    }

    fun move(
        place: MapPlace,
        right: Double,
        down: Double,
    ): MapPlace {
        val x = (x(place.longitude, place.zoom) + right).mod(size(place.zoom))
        val y = (y(place.latitude, place.zoom) + down).coerceIn(0.0, size(place.zoom))
        return place.copy(
            longitude = x / size(place.zoom) * 2 * HALF_TURN - HALF_TURN,
            latitude = atan(sinh(PI * (1 - 2 * y / size(place.zoom)))) * HALF_TURN / PI,
        )
    }
}

object TestMap : MapAdapter {
    private const val LINES = 4.0
    private const val LEAST_ZOOM = 2.0
    private const val MOST_ZOOM = 20.0

    override fun findProblem(): String? = null

    @Composable
    override fun Show(
        setUp: MapSetUp,
        onMove: (MapPlace) -> Unit,
        modifier: Modifier,
    ) {
        val road = Looks.spaces.tiny
        val latest by rememberUpdatedState(setUp.place)
        val line = Looks.colors.mapRoad
        val signs = setUp.signs

        Canvas(
            modifier
                .fillMaxSize()
                .background(Looks.colors.mapLand)
                .pointerInput(Unit) {
                    detectTransformGestures { _, pan, zoom, _ ->
                        val moved = Mercator.move(latest, -pan.x.toDouble() / density, -pan.y.toDouble() / density)
                        onMove(moved.copy(zoom = (moved.zoom + log2(zoom)).coerceIn(LEAST_ZOOM, MOST_ZOOM)))
                    }
                },
        ) {
            val width = road.toPx()
            val place = setUp.place
            val left = Mercator.x(place.longitude, place.zoom) - size.width / density / 2
            val top = Mercator.y(place.latitude, place.zoom) - size.height / density / 2
            val step = Mercator.size(floor(place.zoom)) / 2.0.pow(floor(place.zoom)) / LINES

            drawLines(left, step, size.width) { drawLine(line, Offset(it, 0f), Offset(it, size.height), width) }
            drawLines(top, step, size.height) { drawLine(line, Offset(0f, it), Offset(size.width, it), width) }
            setUp.points.forEach {
                val x = Mercator.x(it.longitude, place.zoom) - left
                val y = Mercator.y(it.latitude, place.zoom) - top
                val sign = signs[it.type] ?: return@forEach
                val middle = Offset(sign.width / 2f, sign.height / 2f)
                drawImage(sign, Offset(x.toFloat() * density, y.toFloat() * density) - middle)
            }
        }
    }

    private fun DrawScope.drawLines(
        start: Double,
        step: Double,
        length: Float,
        draw: (Float) -> Unit,
    ) {
        var next = step - start.mod(step)

        while (next * density < length) {
            draw(next.toFloat() * density)
            next += step
        }
    }
}
