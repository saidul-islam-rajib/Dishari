package platform.app

import platform.app.holemap.Place
import platform.app.reporting.StopRules
import platform.app.reporting.StopWatch
import platform.app.reporting.Whereabouts
import platform.app.reporting.toWholeDegrees
import platform.app.riding.Fix
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertIs
import kotlin.time.Duration.Companion.seconds

class StopWatchTest {
    private val start = Place(23.8, 90.4)
    private val watch = StopWatch(StopRules(5 / 3.6, 2.seconds, 8.seconds, 50.0))

    private fun fix(
        second: Int,
        kmh: Double?,
        metres: Double = 0.0,
        accuracy: Double = 5.0,
        direction: Double? = null,
    ) = Fix(start.moved(0.0, metres), accuracy, second.seconds, kmh?.div(3.6), direction = direction)

    @Test
    fun a_phone_that_stood_long_enough_may_report() {
        watch.take(fix(1, 0.0))
        assertEquals(Whereabouts.Moving, watch.check(2.seconds))
        assertEquals(Whereabouts.Standing(start, 5.0, null), watch.check(3.seconds))
    }

    @Test
    fun a_moving_phone_may_not_and_keeps_its_last_direction() {
        watch.take(fix(1, 30.0, direction = 359.6))
        assertEquals(Whereabouts.Moving, watch.check(4.seconds))
        watch.take(fix(5, 5.0, direction = null))
        assertEquals(Whereabouts.Moving, watch.check(7.seconds))
        watch.take(fix(8, 4.9))
        assertEquals(0, assertIs<Whereabouts.Standing>(watch.check(10.seconds)).direction)
        watch.take(fix(11, 6.0))
        assertEquals(Whereabouts.Moving, watch.check(12.seconds))
    }

    @Test
    fun a_passenger_may_report_from_a_moving_bus() {
        val watch = StopWatch(StopRules(5 / 3.6, 2.seconds, 8.seconds, 50.0, mayMove = true))
        assertEquals(Whereabouts.Unknown, watch.check(1.seconds))
        watch.take(fix(1, 40.0, direction = 90.0))
        assertEquals(Whereabouts.Standing(start, 5.0, 90), watch.check(2.seconds))
        watch.take(fix(3, 40.0, accuracy = 80.0))
        assertEquals(Whereabouts.Unknown, watch.check(4.seconds))
    }

    @Test
    fun a_phone_without_speed_is_judged_by_its_places() {
        watch.take(fix(1, null))
        watch.take(fix(2, null, metres = 20.0))
        assertEquals(Whereabouts.Moving, watch.check(5.seconds))
        watch.take(fix(6, null, metres = 23.0))
        assertIs<Whereabouts.Standing>(watch.check(8.seconds))
    }

    @Test
    fun an_old_an_unsure_or_a_broken_place_is_not_known() {
        assertEquals(Whereabouts.Unknown, watch.check(1.seconds))
        watch.take(fix(1, 0.0, accuracy = Double.NaN))
        assertEquals(Whereabouts.Unknown, watch.check(3.seconds))
        watch.take(fix(4, 0.0, accuracy = 50.0))
        assertIs<Whereabouts.Standing>(watch.check(6.seconds))
        assertEquals(Whereabouts.Unknown, watch.check(13.seconds))
        watch.take(fix(14, 0.0, accuracy = 50.1))
        assertEquals(Whereabouts.Unknown, watch.check(16.seconds))
    }

    @Test
    fun a_fix_that_comes_late_changes_nothing() {
        watch.take(fix(5, 0.0))
        watch.take(fix(4, 40.0))
        watch.take(fix(5, 40.0))
        assertIs<Whereabouts.Standing>(watch.check(7.seconds))
    }

    @Test
    fun directions_stay_inside_the_circle() {
        assertEquals(listOf(0, 0, 359, 90), listOf(0.0, 359.5, 359.4, 90.2).map(Double::toWholeDegrees))
    }
}
