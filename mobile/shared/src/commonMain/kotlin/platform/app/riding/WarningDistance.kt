package platform.app.riding

import platform.app.holemap.Place
import platform.app.settings.SettingValues
import kotlin.math.max
import kotlin.math.pow
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds
import kotlin.time.DurationUnit
import kotlin.time.Instant

data class DistanceRules(
    val slowerSpeed: Double,
    val slowerMetres: Double,
    val fasterSpeed: Double,
    val fasterMetres: Double,
    val poorSightMetres: Double,
    val wantedSpeed: Double,
    val reactTime: Duration,
    val slowing: Double,
    val nightSunDegrees: Double,
    val errorTimes: Double,
    val checkEvery: Duration,
) {
    companion object {
        fun from(settings: SettingValues) =
            DistanceRules(
                slowerSpeed = settings.number("warning.slower_kmh") / KMH_IN_METRES_PER_SECOND,
                slowerMetres = settings.number("warning.slower_metres"),
                fasterSpeed = settings.number("warning.faster_kmh") / KMH_IN_METRES_PER_SECOND,
                fasterMetres = settings.number("warning.faster_metres"),
                poorSightMetres = settings.number("warning.poor_sight_metres"),
                wantedSpeed = settings.number("warning.wanted_kmh") / KMH_IN_METRES_PER_SECOND,
                reactTime = settings.number("warning.react_seconds").seconds,
                slowing = settings.number("warning.slowing"),
                nightSunDegrees = settings.number("warning.night_sun_degrees"),
                errorTimes = settings.number("warning.error_times"),
                checkEvery = settings.number("warning.check_seconds").seconds,
            )
    }
}

class WarningDistance(
    private val rules: DistanceRules,
) {
    fun isNight(
        place: Place,
        now: Instant,
    ): Boolean = Sun.heightAt(place, now) < rules.nightSunDegrees

    fun metresFor(
        speed: Double,
        isHardToSee: Boolean,
    ): Double {
        val chosen = max(chosenMetres(speed), if (isHardToSee) rules.poorSightMetres else 0.0)
        return max(chosen, gentleMetres(speed))
    }

    fun metresFor(
        position: Position,
        conditions: Set<String>,
        now: Instant,
    ): Double {
        val isHardToSee = conditions.isNotEmpty() || isNight(position.place, now)
        val untilNextCheck = position.speed * rules.checkEvery.toDouble(DurationUnit.SECONDS)
        return metresFor(position.speed, isHardToSee) + position.uncertaintyMetres * rules.errorTimes + untilNextCheck
    }

    private fun chosenMetres(speed: Double): Double =
        when {
            speed >= rules.fasterSpeed -> {
                rules.fasterMetres
            }

            speed <= rules.slowerSpeed -> {
                rules.slowerMetres
            }

            else -> {
                val share = (speed - rules.slowerSpeed) / (rules.fasterSpeed - rules.slowerSpeed)
                rules.slowerMetres + share * (rules.fasterMetres - rules.slowerMetres)
            }
        }

    private fun gentleMetres(speed: Double): Double {
        val slowingMetres = (speed.pow(2) - rules.wantedSpeed.pow(2)) / (2 * rules.slowing)
        return speed * rules.reactTime.toDouble(DurationUnit.SECONDS) + max(slowingMetres, 0.0)
    }
}
