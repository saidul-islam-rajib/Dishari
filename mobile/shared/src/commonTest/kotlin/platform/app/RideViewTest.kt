package platform.app

import platform.app.holemap.Danger
import platform.app.holemap.Place
import platform.app.holemap.Road
import platform.app.holemap.RoadHeight
import platform.app.holemap.RoadShape
import platform.app.riding.Fix
import platform.app.riding.Ride
import platform.app.riding.RideRules
import platform.app.riding.RideView
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.seconds

class RideViewTest : ScreenTest() {
    private val start = Place(23.8, 90.4)

    private fun danger(
        direction: Int?,
        id: String = "h",
    ) = Danger(id, "pothole", start.latitude, start.longitude, direction)

    private fun shown(view: RideView) = listOf(null, 0, 90, 170, 224, 226, 315).filter { view.shows(danger(it)) }

    @Test
    fun only_the_opposite_side_and_other_lanes_are_left_out() {
        assertEquals(listOf(null, 0, 90, 226, 315), shown(RideView(0.0, 45.0, true)))
        assertFalse(RideView(0.0, 45.0, true, setOf("h")).shows(danger(0)))
        assertTrue(RideView(0.0, 45.0, true, setOf("other")).shows(danger(0)))
    }

    @Test
    fun everything_is_shown_before_a_ride_without_a_direction_or_when_switched_off() =
        listOf(RideView(), RideView(null, 45.0, true), RideView(0.0, 45.0, false)).forEach {
            assertEquals(7, shown(it).size)
        }

    @Test
    fun a_rider_going_against_a_known_line_still_sees_the_dangers_that_warn() {
        val shape = RoadShape("line", Road.Main, RoadHeight.Ground, listOf(start, start.moved(0.0, 1000.0)))
        val hole = start.moved(0.0, 500.0)
        val known = Danger("h", "pothole", hole.latitude, hole.longitude, 0)

        fun ride(lines: List<RoadShape>): RideView {
            val ride = Ride(RideRules.from(builtInSettings()))
            return (0..20)
                .map { second ->
                    ride.take(Fix(start.moved(0.0, 900.0 - second * 10), 4.0, second.seconds, 10.0, direction = 180.0))
                    ride.check(second.seconds, Replay.noon, mapWith(listOf(known), roads = lines)).view
                }.last()
        }
        assertTrue(ride(listOf(shape)).shows(known))
        assertFalse(ride(emptyList()).shows(known))
    }
}
