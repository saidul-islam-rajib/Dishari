package platform.app

import platform.app.collecting.Bump
import platform.app.collecting.BumpFinder
import platform.app.collecting.BumpRules
import platform.app.collecting.Motion
import platform.app.collecting.Track
import platform.app.holemap.Place
import platform.app.riding.Fix
import kotlin.math.abs
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

class BumpFinderTest : ScreenTest() {
    private val begin = 100.seconds
    private val start = Place(23.8, 90.4)
    private val rules = BumpRules.from(builtInSettings())

    private fun fixes(
        kmh: Double,
        until: Duration,
        lost: ClosedRange<Duration>? = null,
        isPretended: Boolean = false,
    ) = (0..(until / 1.seconds).toInt())
        .map { it.seconds }
        .filterNot { lost != null && it in lost }
        .map {
            Fix(
                start.moved(0.0, kmh / 3.6 * (it / 1.seconds)),
                4.0,
                begin + it,
                kmh / 3.6,
                isPretended = isPretended,
            )
        }

    private fun ride(
        road: DrawnRoad,
        kmh: Double = 40.0,
        until: Duration = 20.seconds,
        lost: ClosedRange<Duration>? = null,
        isPretended: Boolean = false,
        rules: BumpRules = this.rules,
    ): List<Bump> {
        val finder = BumpFinder(rules)
        val events = fixes(kmh, until, lost, isPretended).map { it.at to it } + road.samples(until).map { it.at to it }
        return events.sortedBy { it.first }.flatMap { (_, event) ->
            if (event is Fix) finder.take(event) else finder.take(event as Motion)
        }
    }

    @Test
    fun a_drawn_hole_is_found_once_at_the_right_place() {
        listOf(20.0, 40.0, 60.0).forEach { kmh ->
            val bump = ride(DrawnRoad().hole(8.4.seconds), kmh).single()
            val hole = start.moved(0.0, kmh / 3.6 * 8.4)
            assertTrue(bump.point.place.metresTo(hole) < 2, "$kmh: ${bump.point.place.metresTo(hole)} metres")
            assertTrue(bump.startsDown)
            assertTrue(bump.strength > 5)
            assertEquals(kmh / 3.6, bump.point.speed, 0.01)
            assertTrue(bump.shape.size in 145..155)
        }
    }

    @Test
    fun a_speed_breaker_starts_upwards() {
        val bump = ride(DrawnRoad().breaker(8.seconds)).single()
        assertTrue(!bump.startsDown)
    }

    @Test
    fun the_way_the_phone_is_fixed_changes_nothing() {
        listOf(0.0, 1.0, 1.57, 3.0).forEach { tilt ->
            assertEquals(1, ride(DrawnRoad(tilt = tilt).hole(8.seconds)).size, "tilt $tilt")
        }
    }

    @Test
    fun two_holes_apart_are_two_and_both_wheels_in_one_hole_are_one() {
        assertEquals(2, ride(DrawnRoad().hole(8.seconds).hole(10.seconds)).size)
        assertEquals(1, ride(DrawnRoad().hole(8.seconds).hole(8.2.seconds, 9.0)).size)
    }

    @Test
    fun hard_braking_is_no_bump() = assertEquals(0, ride(DrawnRoad().brake(8.seconds..11.seconds, -7.0)).size)

    @Test
    fun a_standing_engine_and_a_push_while_standing_are_no_bumps() {
        assertEquals(0, ride(DrawnRoad().engine(6.0), kmh = 0.0).size)
        assertEquals(0, ride(DrawnRoad().hole(8.seconds), kmh = 9.0).size)
        assertEquals(1, ride(DrawnRoad().hole(8.seconds), kmh = 11.0).size)
    }

    @Test
    fun a_phone_that_falls_is_no_bump() = assertEquals(0, ride(DrawnRoad().drop(8.seconds)).size)

    @Test
    fun on_a_rough_road_only_what_stands_out_counts() {
        val rough = DrawnRoad().engine(6.0).hole(12.seconds, 5.0)
        assertEquals(0, ride(rough).size)
        val deep = DrawnRoad().engine(6.0).hole(12.seconds, 45.0)
        assertEquals(1, ride(deep).size)
    }

    @Test
    fun a_small_bump_follows_the_setting() {
        assertEquals(0, ride(DrawnRoad().hole(8.seconds, 3.0)).size)
        assertEquals(1, ride(DrawnRoad().hole(8.seconds, 5.0), rules = rules.copy(leastStrength = 2.0)).size)
    }

    @Test
    fun without_a_known_place_there_is_no_bump() {
        assertEquals(0, ride(DrawnRoad().hole(8.4.seconds), lost = 7.seconds..12.seconds).size)
        assertEquals(1, ride(DrawnRoad().hole(8.4.seconds), lost = 8.seconds..9.seconds).size)
        assertEquals(0, ride(DrawnRoad().hole(8.4.seconds), lost = 5.seconds..20.seconds).size)
        assertEquals(0, ride(DrawnRoad().hole(8.4.seconds), isPretended = true).size)
    }

    @Test
    fun a_pause_of_the_sensor_starts_again_without_a_false_bump() {
        val road = DrawnRoad().samples(5.seconds) + DrawnRoad(from = 110.seconds, tilt = 2.0).samples(5.seconds)
        val finder = BumpFinder(rules)
        fixes(40.0, 20.seconds).forEach { assertTrue(finder.take(it).isEmpty()) }
        assertTrue(road.flatMap(finder::take).isEmpty())
        assertTrue(finder.take(road.first()).isEmpty())
    }

    @Test
    fun a_place_between_two_positions_is_found_by_time() {
        val track = Track()
        assertNull(track.pointAt(begin))
        fixes(36.0, 40.seconds).forEach(track::take)
        val point = track.pointAt(begin + 20.5.seconds)!!
        assertTrue(abs(point.place.metresTo(start) - 205) < 0.5)
        assertNull(track.pointAt(begin + 41.seconds))
        assertNull(track.pointAt(begin + 5.seconds))
        val exact = track.pointAt(begin + 40.seconds)!!
        assertEquals(10.0, exact.speed, 0.001)
        track.take(Fix(start, 1.0, begin + 40.seconds))
        assertEquals(exact, track.pointAt(begin + 40.seconds))
    }

    @Test
    fun a_position_without_a_speed_gets_one_from_the_distance() {
        val track = Track()
        track.take(Fix(start, 4.0, begin))
        track.take(Fix(start.moved(90.0, 20.0), 9.0, begin + 2.seconds))
        val point = track.pointAt(begin + 500.milliseconds)!!
        assertEquals(10.0, point.speed, 0.05)
        assertEquals(9.0, point.accuracyMetres)
        assertEquals(0.0, track.pointAt(begin)!!.speed)
    }
}
