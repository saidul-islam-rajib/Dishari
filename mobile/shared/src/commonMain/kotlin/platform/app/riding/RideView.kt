package platform.app.riding

import platform.app.holemap.Danger
import platform.app.holemap.HALF_CIRCLE
import platform.app.holemap.angleBetween

fun Danger.isOpposite(
    riderDirection: Double,
    turnDegrees: Double,
): Boolean = direction?.let { angleBetween(it.toDouble(), riderDirection) >= HALF_CIRCLE - turnDegrees } ?: false

data class RideView(
    val direction: Double? = null,
    val turnDegrees: Double = 0.0,
    val hidesOpposite: Boolean = false,
    val inOtherLanes: Set<String> = emptySet(),
) {
    fun shows(danger: Danger): Boolean {
        val isOpposite = hidesOpposite && direction?.let { danger.isOpposite(it, turnDegrees) } ?: false
        return !isOpposite && danger.id !in inOtherLanes
    }
}
