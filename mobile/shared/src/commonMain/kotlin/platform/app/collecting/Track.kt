package platform.app.collecting

import platform.app.holemap.Place
import platform.app.riding.Fix
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds

data class TrackPoint(
    val place: Place,
    val accuracyMetres: Double,
    val speed: Double,
)

class Track(
    private val longestGap: Duration = 4.seconds,
    private val mostFixes: Int = 30,
) {
    private val fixes = ArrayDeque<Fix>()

    val lastAt: Duration? get() = fixes.lastOrNull()?.at

    fun take(fix: Fix) {
        if (fix.isPretended || fixes.lastOrNull()?.let { fix.at <= it.at } == true) return
        fixes.addLast(fix)
        if (fixes.size > mostFixes) fixes.removeFirst()
    }

    fun pointAt(at: Duration): TrackPoint? {
        val after = fixes.firstOrNull { it.at >= at } ?: return null
        val before = fixes.lastOrNull { it.at <= at } ?: return null
        val gap = after.at - before.at
        if (gap > longestGap) return null
        val share = if (gap == Duration.ZERO) 0.0 else (at - before.at) / gap
        val metres = before.place.metresTo(after.place)
        val speed = before.speed ?: if (gap == Duration.ZERO) 0.0 else metres / (gap / 1.seconds)

        return TrackPoint(
            Place(
                mix(before.place.latitude, after.place.latitude, share),
                mix(before.place.longitude, after.place.longitude, share),
            ),
            maxOf(before.accuracyMetres, after.accuracyMetres),
            speed,
        )
    }

    private fun mix(
        first: Double,
        second: Double,
        share: Double,
    ) = first + (second - first) * share
}
