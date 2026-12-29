package platform.app

import platform.app.holemap.Place
import platform.app.riding.DistanceRules
import platform.app.riding.Position
import platform.app.riding.Sun
import platform.app.riding.WarningDistance
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

val sampleDistanceRules =
    DistanceRules(40 / 3.6, 200.0, 60 / 3.6, 400.0, 400.0, 20 / 3.6, 4.seconds, 1.5, 0.0, 2.0, 250.milliseconds)

class WarningDistanceTest : ScreenTest() {
    private val dhaka = Place(23.8, 90.4)
    private val noon = Instant.parse("2026-12-21T06:00:00Z")
    private val distance = WarningDistance(sampleDistanceRules)

    private fun metres(
        kmh: Double,
        isHardToSee: Boolean = false,
    ) = distance.metresFor(kmh / 3.6, isHardToSee)

    @Test
    fun each_speed_has_its_distance() {
        assertEquals(200.0, metres(0.0))
        assertEquals(200.0, metres(15.0))
        assertEquals(200.0, metres(40.0))
        assertEquals(250.0, metres(45.0), 0.001)
        assertEquals(300.0, metres(50.0), 0.001)
        assertEquals(400.0, metres(60.0), 0.001)
    }

    @Test
    fun poor_sight_is_never_nearer_than_its_own_distance() {
        assertEquals(400.0, metres(10.0, true))
        assertEquals(400.0, metres(60.0, true))
        assertTrue(metres(110.0, true) > 400)
    }

    @Test
    fun a_very_fast_rider_is_warned_earlier_than_the_setting() {
        assertEquals(400.0, metres(80.0))
        assertEquals(493.4, metres(120.0), 0.5)
    }

    @Test
    fun gentle_slowing_is_possible_at_every_usual_speed() {
        (10..100 step 5).forEach { kmh ->
            val speed = kmh / 3.6
            val left = metres(kmh.toDouble()) - speed * 4
            val needed = (speed * speed - (20 / 3.6) * (20 / 3.6)) / (2 * 1.5)
            assertTrue(left >= needed - 0.001, "$kmh")
        }
    }

    @Test
    fun two_equal_or_exchanged_speeds_still_give_a_distance() {
        listOf(40.0, 30.0).forEach { faster ->
            val odd = WarningDistance(sampleDistanceRules.copy(fasterSpeed = faster / 3.6))
            assertEquals(400.0, odd.metresFor(40 / 3.6, false))
            assertEquals(200.0, odd.metresFor(20 / 3.6, false))
        }
    }

    @Test
    fun the_sun_is_where_the_almanac_says() {
        listOf(
            "2026-06-20T23:11:58Z" to -0.833,
            "2026-06-21T12:44:18Z" to 0.0,
            "2026-12-21T00:40:20Z" to 0.0,
            "2026-12-21T11:16:23Z" to -0.833,
            "2026-03-20T12:05:45Z" to 0.0,
            "2026-11-03T00:05:19Z" to -0.833,
        ).forEach { (time, height) -> assertEquals(height, Sun.heightAt(dhaka, Instant.parse(time)), 0.1, time) }
    }

    @Test
    fun night_starts_at_sunset_and_ends_at_sunrise() {
        val sunset = Instant.parse("2026-12-21T11:12:21Z")
        val sunrise = Instant.parse("2026-12-21T00:40:20Z")
        assertFalse(distance.isNight(dhaka, sunset - 2.minutes))
        assertTrue(distance.isNight(dhaka, sunset + 2.minutes))
        assertTrue(distance.isNight(dhaka, sunrise - 2.minutes))
        assertFalse(distance.isNight(dhaka, sunrise + 2.minutes))
        assertFalse(distance.isNight(dhaka, noon))
    }

    @Test
    fun every_condition_and_the_night_warn_earlier() {
        val position = Position(dhaka, 40 / 3.6, 0.0, 4.0, true, 0.seconds)
        val extra = 2 * 4.0 + 40 / 3.6 / 4
        assertEquals(200 + extra, distance.metresFor(position, emptySet(), noon), 0.001)
        assertEquals(400 + extra, distance.metresFor(position, setOf("a_new_condition"), noon), 0.001)
        assertEquals(
            400 + extra,
            distance.metresFor(position, emptySet(), Instant.parse("2026-12-21T18:00:00Z")),
            0.001,
        )
    }

    @Test
    fun the_rules_come_from_the_settings() {
        assertEquals(sampleDistanceRules, DistanceRules.from(builtInSettings()))
    }
}
