package platform.app.reporting

import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.KMH_IN_METRES_PER_SECOND
import platform.app.riding.Seat
import platform.app.settings.SettingValues
import kotlin.math.roundToInt
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds
import kotlin.time.DurationUnit

private const val WHOLE_CIRCLE = 360

data class StopRules(
    val stillSpeed: Double,
    val stillFor: Duration,
    val fresh: Duration,
    val leastAccuracyMetres: Double,
    val mayMove: Boolean = false,
) {
    companion object {
        fun from(
            settings: SettingValues,
            limits: ReportLimits,
            seat: Seat = Seat.Driver,
        ) = StopRules(
            stillSpeed = settings.number("report.still_kmh") / KMH_IN_METRES_PER_SECOND,
            stillFor = settings.number("report.still_seconds").seconds,
            fresh = settings.number("report.wait_seconds").seconds,
            leastAccuracyMetres = limits.leastAccuracyMetres.toDouble(),
            mayMove = seat == Seat.Passenger,
        )
    }
}

sealed interface Whereabouts {
    data object Unknown : Whereabouts

    data object Moving : Whereabouts

    data class Standing(
        val place: Place,
        val accuracyMetres: Double,
        val direction: Int?,
    ) : Whereabouts
}

class StopWatch(
    private val rules: StopRules,
) {
    private var last: Fix? = null
    private var stillSince: Duration? = null
    private var direction: Double? = null

    fun take(fix: Fix) {
        if (!fix.isReal || last?.let { fix.at <= it.at } == true) return
        val speed = fix.speed ?: last?.let { speedBetween(it, fix) } ?: 0.0

        if (speed >= rules.stillSpeed) {
            stillSince = null
            direction = fix.direction ?: direction
        } else {
            stillSince = stillSince ?: fix.at
        }

        last = fix
    }

    fun check(at: Duration): Whereabouts {
        val fix = last?.takeIf { at - it.at <= rules.fresh } ?: return Whereabouts.Unknown
        val since = stillSince

        return when {
            !rules.mayMove && (since == null || at - since < rules.stillFor) -> Whereabouts.Moving
            fix.accuracyMetres > rules.leastAccuracyMetres -> Whereabouts.Unknown
            else -> Whereabouts.Standing(fix.place, fix.accuracyMetres, direction?.toWholeDegrees())
        }
    }

    private fun speedBetween(
        before: Fix,
        after: Fix,
    ): Double {
        val metres = before.place.metresTo(after.place) - maxOf(before.accuracyMetres, after.accuracyMetres)
        return maxOf(metres, 0.0) / (after.at - before.at).toDouble(DurationUnit.SECONDS)
    }
}

fun Double.toWholeDegrees(): Int = roundToInt().mod(WHOLE_CIRCLE)
