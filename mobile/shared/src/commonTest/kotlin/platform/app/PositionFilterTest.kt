package platform.app

import platform.app.holemap.Place
import platform.app.holemap.angleBetween
import platform.app.riding.Fix
import platform.app.riding.PositionFilter
import platform.app.riding.PositionRules
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.ln
import kotlin.math.sqrt
import kotlin.random.Random
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.seconds

val samplePositionRules = PositionRules(25.0, 3, 5.seconds, 4.0, 3.0, 4 / 3.6)

fun Random.nextError(size: Double): Double = sqrt(-2 * ln(1 - nextDouble())) * cos(2 * PI * nextDouble()) * size

class PositionFilterTest : ScreenTest() {
    private val start = Place(23.8, 90.4)
    private val speed = 40 / 3.6
    private val filter = PositionFilter(samplePositionRules)

    private fun at(second: Int) = start.moved(30.0, speed * second)

    private fun fix(
        second: Int,
        place: Place = at(second),
        accuracy: Double = 5.0,
        speed: Double? = this.speed,
        direction: Double? = 30.0,
    ) = Fix(place, accuracy, second.seconds, speed, null, direction)

    private fun ride(seconds: IntRange) = seconds.forEach { filter.take(fix(it)) }

    private fun position(second: Int) = assertNotNull(filter.positionAt(second.seconds))

    @Test
    fun nothing_is_known_before_the_first_position() {
        assertNull(filter.positionAt(1.seconds))
    }

    @Test
    fun a_steady_ride_is_known_after_a_few_positions() {
        ride(0..1)
        assertFalse(position(1).isSteady)
        ride(2..2)
        val known = position(2)
        assertTrue(known.isSteady)
        assertEquals(speed, known.speed, 0.2)
        assertEquals(30.0, known.direction!!, 1.0)
        assertTrue(known.place.metresTo(at(2)) < 1)
    }

    @Test
    fun a_shaky_ride_becomes_calmer_than_the_phone_reports() {
        val random = Random(7)
        var shaky = 0.0
        var calm = 0.0

        for (second in 0..300) {
            val reported = at(second).moved(0.0, random.nextError(8.0)).moved(90.0, random.nextError(8.0))
            filter.take(
                fix(second, reported, 8.0, speed + random.nextError(0.5), 30 + random.nextError(5.0)),
            )

            if (second > 10) {
                shaky += reported.metresTo(at(second))
                calm += position(second).place.metresTo(at(second))
                assertTrue(position(second).isSteady)
                assertTrue(angleBetween(30.0, position(second).direction!!) < 15)
            }
        }

        assertTrue(calm < shaky / 2, "$calm of $shaky")
    }

    @Test
    fun the_speed_is_learned_from_places_alone() {
        (0..15).forEach { filter.take(fix(it, speed = null, direction = null)) }
        assertEquals(speed, position(15).speed, 0.5)
        assertEquals(30.0, position(15).direction!!, 2.0)
    }

    @Test
    fun one_jump_is_not_believed_and_pauses_until_the_position_is_steady() {
        ride(0..10)
        filter.take(fix(11, at(11).moved(120.0, 150.0)))
        val jumped = position(11)
        assertFalse(jumped.isSteady)
        assertTrue(jumped.place.metresTo(at(11)) < 2)

        ride(12..13)
        assertFalse(position(13).isSteady)
        ride(14..14)
        assertTrue(position(14).isSteady)
    }

    @Test
    fun a_position_that_stays_elsewhere_is_believed_in_the_end() {
        ride(0..10)
        (11..13).forEach { filter.take(fix(it, at(it).moved(120.0, 400.0))) }
        assertFalse(position(13).isSteady)
        (14..15).forEach { filter.take(fix(it, at(it).moved(120.0, 400.0))) }
        assertTrue(position(15).isSteady)
        assertTrue(position(15).place.metresTo(at(15).moved(120.0, 400.0)) < 3)
    }

    @Test
    fun missing_positions_are_calculated_for_a_while_and_then_it_pauses() {
        ride(0..10)
        assertTrue(position(13).isSteady)
        assertTrue(position(13).place.metresTo(at(13)) < 3)
        assertFalse(position(16).isSteady)

        ride(30..31)
        assertFalse(position(31).isSteady)
        ride(32..32)
        assertTrue(position(32).isSteady)
    }

    @Test
    fun a_very_unsure_position_pauses() {
        (0..5).forEach { filter.take(fix(it, accuracy = 200.0, speed = null, direction = null)) }
        assertFalse(position(5).isSteady)
        assertTrue(position(5).uncertaintyMetres > 25)
    }

    @Test
    fun standing_still_keeps_the_last_direction() {
        ride(0..10)
        val stop = at(10)
        (11..40).forEach { filter.take(fix(it, stop, speed = 0.0, direction = (it * 77) % 360.0)) }
        val waiting = position(40)
        assertTrue(waiting.isSteady)
        assertTrue(waiting.speed < 0.3)
        assertTrue(angleBetween(30.0, waiting.direction!!) < 10)
        assertTrue(waiting.place.metresTo(stop) < 3)
    }

    @Test
    fun a_clock_that_goes_back_is_ignored_or_starts_again() {
        ride(0..10)
        filter.take(fix(9, start))
        filter.take(fix(10, start))
        assertTrue(position(10).isSteady)
        assertTrue(position(10).place.metresTo(at(10)) < 1)
        assertEquals(10.seconds, position(3).at)

        filter.take(fix(2))
        assertFalse(position(2).isSteady)
        ride(3..4)
        assertTrue(position(4).isSteady)
    }

    @Test
    fun values_that_mean_nothing_are_ignored() {
        filter.take(fix(0, Place(Double.NaN, 90.4)))
        filter.take(fix(0, Place(95.0, 90.4)))
        filter.take(fix(0, accuracy = Double.NaN))
        assertNull(filter.positionAt(0.seconds))

        (0..5).forEach { filter.take(fix(it, accuracy = 0.0, speed = -1.0, direction = Double.NaN)) }
        assertEquals(speed, position(5).speed, 2.0)
        assertTrue(position(5).uncertaintyMetres > 0)
    }

    @Test
    fun the_rules_come_from_the_settings() {
        val rules = PositionRules.from(builtInSettings())
        assertEquals(samplePositionRules, rules)
    }
}
