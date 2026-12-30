package platform.app.riding

import kotlin.math.roundToInt

private const val STEP_METRES = 10

data class Facing(
    val type: String,
    val isSeveral: Boolean,
    val dangers: Set<String>,
    val metres: Double,
    val startMetres: Double = metres,
) {
    val shownMetres: Int get() = (metres / STEP_METRES).roundToInt().coerceAtLeast(1) * STEP_METRES

    val closeness: Float
        get() = if (startMetres <= 0) 1f else (1 - metres / startMetres).coerceIn(0.0, 1.0).toFloat()
}

fun Facing?.next(moment: RideMoment): Facing? {
    val warning = moment.warning

    if (warning != null) {
        val start = this?.startMetres?.takeIf { dangers == warning.dangers } ?: warning.metres
        return Facing(warning.type, warning.isSeveral, warning.dangers, warning.metres, maxOf(start, warning.metres))
    }

    val metres = this?.dangers?.mapNotNull(moment.ahead::get)?.minOrNull() ?: return null
    return copy(metres = metres)
}
