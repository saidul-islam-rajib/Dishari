package platform.app.riding

import platform.app.holemap.FULL_CIRCLE
import platform.app.holemap.Place
import platform.app.holemap.degrees
import platform.app.holemap.radians
import kotlin.math.asin
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.sin
import kotlin.time.DurationUnit
import kotlin.time.Instant

object Sun {
    private const val NOON_OF_2000 = 946_728_000L
    private const val HOURS_IN_DAY = 24
    private const val ANOMALY = 357.529
    private const val ANOMALY_A_DAY = 0.985_600_28
    private const val MIDDLE_WAY = 280.459
    private const val MIDDLE_WAY_A_DAY = 0.985_647_36
    private const val FIRST_CORRECTION = 1.915
    private const val SECOND_CORRECTION = 0.020
    private const val TILT = 23.439
    private const val EARTH_TURN = 18.697_374_558
    private const val EARTH_TURN_A_DAY = 24.065_709_824_419_08

    fun heightAt(
        place: Place,
        now: Instant,
    ): Double {
        val days = (now - Instant.fromEpochSeconds(NOON_OF_2000)).toDouble(DurationUnit.DAYS)
        val anomaly = radians(ANOMALY + ANOMALY_A_DAY * days)
        val correction = FIRST_CORRECTION * sin(anomaly) + SECOND_CORRECTION * sin(2 * anomaly)
        val way = radians(MIDDLE_WAY + MIDDLE_WAY_A_DAY * days + correction)
        val tilt = radians(TILT)
        val east = atan2(cos(tilt) * sin(way), cos(way))
        val north = asin(sin(tilt) * sin(way))
        val turned =
            radians((EARTH_TURN + EARTH_TURN_A_DAY * days) * FULL_CIRCLE / HOURS_IN_DAY + place.longitude) - east
        val latitude = radians(place.latitude)
        return degrees(asin(sin(latitude) * sin(north) + cos(latitude) * cos(north) * cos(turned)))
    }
}
