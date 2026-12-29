package platform.app.riding

import platform.app.holemap.Flat
import platform.app.holemap.Plane
import platform.app.holemap.radians
import platform.app.settings.SettingValues
import kotlin.math.max
import kotlin.math.pow
import kotlin.math.sqrt
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds
import kotlin.time.DurationUnit

const val KMH_IN_METRES_PER_SECOND = 3.6

data class PositionRules(
    val widestMetres: Double,
    val steadyCount: Int,
    val lostAfter: Duration,
    val jumpLimit: Double,
    val changeOfSpeed: Double,
    val stillSpeed: Double,
) {
    companion object {
        fun from(settings: SettingValues) =
            PositionRules(
                widestMetres = settings.number("position.widest_metres"),
                steadyCount = settings.wholeNumber("position.steady_count"),
                lostAfter = settings.number("position.lost_seconds").seconds,
                jumpLimit = settings.number("position.jump_limit"),
                changeOfSpeed = settings.number("position.change_of_speed"),
                stillSpeed = settings.number("position.still_speed_kmh") / KMH_IN_METRES_PER_SECOND,
            )
    }
}

class PositionFilter(
    private val rules: PositionRules,
) {
    private var track: Track? = null

    fun take(fix: Fix) {
        if (!fix.isReal) return
        val known = track

        if (known == null || (fix.at - known.believedAt).absoluteValue > rules.lostAfter) {
            track = Track.start(fix, rules)
        } else if (fix.at > known.at) {
            known.moveTo(fix.at)

            if (!known.believe(fix) && known.refused >= rules.steadyCount) {
                track = Track.start(fix, rules)
            }
        }
    }

    fun positionAt(now: Duration): Position? {
        val known = track ?: return null
        return known.describe(maxOf(now, known.at))
    }
}

private data class Doubt(
    val place: Double,
    val shared: Double,
    val speed: Double,
) {
    fun after(
        seconds: Double,
        changeOfSpeed: Double,
    ): Doubt {
        val noise = changeOfSpeed.pow(2)
        return Doubt(
            place + 2 * seconds * shared + seconds.pow(2) * speed + noise * seconds.pow(4) / 4,
            shared + seconds * speed + noise * seconds.pow(3) / 2,
            speed + noise * seconds.pow(2),
        )
    }

    fun knowingPlace(noise: Double): Doubt {
        val kept = noise / (place + noise)
        return Doubt(place * kept, shared * kept, speed - shared.pow(2) / (place + noise))
    }

    fun knowingSpeed(noise: Double): Doubt {
        val kept = noise / (speed + noise)
        return Doubt(place - shared.pow(2) / (speed + noise), shared * kept, speed * kept)
    }
}

private class Track(
    private val rules: PositionRules,
    private val plane: Plane,
    private var spot: Flat,
    private var way: Flat,
    private var doubt: Doubt,
    private var direction: Double?,
    private var accuracyMetres: Double,
    var at: Duration,
) {
    var believedAt: Duration = at
        private set

    var refused = 0
        private set

    private var believed = 1

    fun moveTo(next: Duration) {
        val seconds = (next - at).toDouble(DurationUnit.SECONDS)
        spot += way * seconds
        doubt = doubt.after(seconds, rules.changeOfSpeed)
        at = next
    }

    fun believe(fix: Fix): Boolean {
        val noise = fix.placeNoise
        val jump = plane.toFlat(fix.place) - spot

        if (jump.length > rules.jumpLimit * sqrt(doubt.place + noise)) {
            refused += 1
            believed = 0
            return false
        }

        val trust = doubt.place + noise
        spot += jump * (doubt.place / trust)
        way += jump * (doubt.shared / trust)
        doubt = doubt.knowingPlace(noise)
        fix.way?.let { learnWay(it, fix.wayNoise) }
        refused = 0
        believed += 1
        believedAt = at
        accuracyMetres = fix.accuracyMetres
        if (way.length >= rules.stillSpeed) direction = way.direction
        return true
    }

    private fun learnWay(
        measured: Flat,
        noise: Double,
    ) {
        val change = measured - way
        val trust = doubt.speed + noise
        spot += change * (doubt.shared / trust)
        way += change * (doubt.speed / trust)
        doubt = doubt.knowingSpeed(noise)
    }

    fun describe(now: Duration): Position {
        val seconds = (now - at).toDouble(DurationUnit.SECONDS)
        val uncertainty = sqrt(doubt.after(seconds, rules.changeOfSpeed).place)
        return Position(
            place = plane.toPlace(spot + way * seconds),
            speed = way.length,
            direction = direction,
            uncertaintyMetres = uncertainty,
            isSteady =
                believed >= rules.steadyCount &&
                    uncertainty <= rules.widestMetres &&
                    now - believedAt <= rules.lostAfter,
            at = now,
            accuracyMetres = accuracyMetres,
        )
    }

    companion object {
        private const val UNKNOWN_SPEED = 30.0
        private const val SMALLEST_PLACE_ERROR = 2.0
        private const val USUAL_SPEED_ERROR = 1.0
        private const val USUAL_DIRECTION_ERROR = 10.0

        private val Fix.placeNoise get() = max(accuracyMetres, SMALLEST_PLACE_ERROR).pow(2)

        private val Fix.way: Flat?
            get() {
                val known = speed?.takeIf { it.isFinite() && it >= 0 } ?: return null
                if (known == 0.0) return Flat.Zero
                return direction?.takeIf { it.isFinite() }?.let { Flat.of(it, known) }
            }

        private val Fix.wayNoise: Double
            get() {
                val sideways = (speed ?: 0.0) * radians(directionAccuracy ?: USUAL_DIRECTION_ERROR)
                return max(speedAccuracy ?: USUAL_SPEED_ERROR, sideways).pow(2)
            }

        fun start(
            fix: Fix,
            rules: PositionRules,
        ): Track {
            val way = fix.way
            val speedDoubt = if (way == null) UNKNOWN_SPEED.pow(2) else fix.wayNoise
            return Track(
                rules = rules,
                plane = Plane(fix.place),
                spot = Flat.Zero,
                way = way ?: Flat.Zero,
                doubt = Doubt(fix.placeNoise, 0.0, speedDoubt),
                direction = way?.takeIf { it.length >= rules.stillSpeed }?.direction,
                accuracyMetres = fix.accuracyMetres,
                at = fix.at,
            )
        }
    }
}
