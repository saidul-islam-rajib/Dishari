package platform.app.riding

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.update
import platform.app.holemap.Place

data class TrailPoint(
    val place: Place,
    val isPretended: Boolean,
)

class Trail(
    private val leastAccuracyMetres: Double,
    private val apartMetres: Double = 25.0,
    private val mostPoints: Int = 5000,
) {
    private val kept = MutableStateFlow(emptyList<TrailPoint>())

    fun take(fix: Fix) {
        if (!fix.isReal || fix.accuracyMetres > leastAccuracyMetres) return
        val point = TrailPoint(fix.place, fix.isPretended)

        kept.update { points ->
            val last = points.lastOrNull()
            val isSame =
                last != null && last.isPretended == point.isPretended && last.place.metresTo(point.place) < apartMetres
            if (isSame) points else (points + point).takeLast(mostPoints)
        }
    }

    fun nearestTo(place: Place): TrailPoint? = kept.value.minByOrNull { it.place.metresTo(place) }
}
