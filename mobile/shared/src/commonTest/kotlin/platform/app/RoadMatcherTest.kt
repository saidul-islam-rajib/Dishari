package platform.app

import platform.app.holemap.Danger
import platform.app.holemap.Place
import platform.app.holemap.Road
import platform.app.holemap.RoadHeight
import platform.app.holemap.RoadLine
import platform.app.holemap.RoadShape
import platform.app.holemap.toDirection
import platform.app.riding.Position
import platform.app.riding.RoadMatcher
import platform.app.riding.RoadRules
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.seconds

val sampleRoadRules = RoadRules(45.0, 15.0, 8.0, 15.0, 6.0, 8.seconds, 600.0, true)

class RoadMatcherTest : ScreenTest() {
    private val start = Place(23.8, 90.4)
    private var second = 0

    private fun hole(
        place: Place,
        direction: Int? = 0,
        road: Road = Road.Main,
        height: RoadHeight = RoadHeight.Ground,
        needsMatch: Boolean = false,
    ) = Danger(
        "h",
        "pothole",
        place.latitude,
        place.longitude,
        direction,
        road = road,
        height = height,
        needsRoadMatch = needsMatch,
    )

    private fun line(
        vararg points: Place,
        road: Road = Road.Main,
        height: RoadHeight = RoadHeight.Ground,
    ) = RoadLine(RoadShape(points.hashCode().toString(), road, height, points.toList()))

    private val both = sampleRoadRules.copy(oppositeIsSilent = false)

    private fun matcher(vararg lines: RoadLine) = RoadMatcher(sampleRoadRules, lines.toList())

    private fun position(
        place: Place,
        direction: Double?,
    ) = Position(place, 10.0, direction, 5.0, true, (second++).seconds)

    private fun RoadMatcher.ride(
        from: Place,
        direction: Double,
        metres: Int,
        hole: Danger,
    ): Double? {
        val last =
            (0..metres step 10)
                .map {
                    position(
                        from.moved(direction, it.toDouble()),
                        direction,
                    )
                }.onEach(::take)
                .last()
        return findAhead(last, listOf(hole)).singleOrNull()?.metres
    }

    private fun Place.north(metres: Double) = moved(0.0, metres)

    private fun Place.east(metres: Double) = moved(90.0, metres)

    @Test
    fun a_hole_ahead_is_found_without_any_road_line() {
        assertEquals(150.0, matcher().ride(start, 0.0, 50, hole(start.north(200.0)))!!, 0.5)
        assertEquals(150.0, matcher().ride(start, 0.0, 50, hole(start.north(200.0), null))!!, 0.5)
        assertEquals(150.0, matcher().ride(start, 0.0, 50, hole(start.north(200.0).east(30.0)))!!, 0.5)
        assertNull(matcher().ride(start, 0.0, 50, hole(start.north(200.0).east(60.0))))
        assertNull(matcher().ride(start, 0.0, 50, hole(start.north(40.0))))
        assertNull(matcher().ride(start, 0.0, 50, hole(start.north(700.0))))
    }

    @Test
    fun the_opposite_side_stays_silent_both_ways() {
        val other = hole(start.north(200.0).east(8.0), 180)
        assertNull(matcher().ride(start, 0.0, 50, other))
        assertNotNull(matcher().ride(start.north(400.0), 180.0, 50, other))
        assertNotNull(matcher().ride(start, 350.0, 20, hole(start.north(100.0), 10)))
    }

    @Test
    fun a_turn_forgets_the_old_road_at_once() {
        val matcher = matcher()
        val old = hole(start.north(200.0), null)
        assertNotNull(matcher.ride(start, 0.0, 50, old))
        assertNull(matcher.ride(start.north(60.0), 90.0, 10, old))
    }

    @Test
    fun a_u_turn_changes_the_side() {
        val matcher = matcher()
        val back = hole(start, 180)
        assertNull(matcher.ride(start.north(50.0), 0.0, 100, back))
        assertNotNull(matcher.ride(start.north(150.0).east(8.0), 180.0, 10, back))
    }

    @Test
    fun distance_follows_the_bends_of_a_known_road() {
        val corner = start.north(100.0)
        val road = line(start, corner, corner.east(100.0))
        val hole = hole(corner.east(50.0), 90)
        assertEquals(100.0, matcher(road).ride(start, 0.0, 50, hole)!!, 0.5)
        assertNull(matcher().ride(start, 0.0, 50, hole))
    }

    @Test
    fun a_road_goes_on_from_one_line_to_the_next_both_ways() {
        val points = listOf(0.0, 200.0, 400.0, 600.0).map { start.north(it) }
        val lines = points.zipWithNext { from, to -> line(from, to, height = RoadHeight.Raised) }.toTypedArray()
        val hole = hole(start.north(450.0), null, height = RoadHeight.Raised)

        assertEquals(390.0, matcher(*lines).ride(start.north(10.0), 0.0, 50, hole)!!, 0.5)
        val back = hole(start.north(150.0), null, height = RoadHeight.Raised)
        assertEquals(390.0, matcher(*lines).ride(start.north(590.0), 180.0, 50, back)!!, 0.5)
        assertNull(matcher(lines[0], lines[2]).ride(start.north(10.0), 0.0, 50, hole))
        assertNull(matcher(*lines).ride(start.north(10.0), 0.0, 50, hole.copy(latitude = start.north(9000.0).latitude)))
    }

    @Test
    fun lines_in_a_circle_do_not_go_round_forever() {
        val corners = listOf(start, start.north(100.0), start.north(100.0).east(20.0), start.east(20.0), start)
        val lines = corners.zipWithNext { from, to -> line(from, to) }.toTypedArray()
        assertNull(
            matcher(*lines).ride(start.north(10.0), 0.0, 50, hole(start.north(400.0).east(300.0), needsMatch = true)),
        )
    }

    @Test
    fun only_near_lines_are_looked_at() {
        val long = line(start, start.north(5000.0))
        assertTrue(long.isNear(start.north(4900.0).east(50.0), 100.0))
        assertFalse(long.isNear(start.east(5200.0), 100.0))
        assertFalse(line().isNear(start, 100.0))
    }

    @Test
    fun riding_on_the_wrong_side_still_warns() {
        val own = line(start, start.north(500.0))
        val other = line(start.north(500.0).east(12.0), start.east(12.0))
        val hole = hole(start.north(200.0).east(12.0), 180)

        assertNull(matcher(own, other).ride(start.north(10.0), 0.0, 60, hole))
        val matcher = matcher(own, other)
        assertEquals(130.0, matcher.ride(start.north(10.0).east(12.0), 0.0, 60, hole)!!, 0.5)
        assertTrue(matcher.match!!.isAgainst)
    }

    @Test
    fun a_service_lane_is_a_separate_road() {
        val main = line(start, start.north(500.0))
        val lane = line(start.east(12.0), start.north(500.0).east(12.0), road = Road.ServiceLane)
        val inLane = hole(start.north(200.0).east(12.0), road = Road.ServiceLane)
        val onMain = hole(start.north(200.0))

        assertNull(matcher(main, lane).ride(start.north(10.0), 0.0, 60, inLane))
        assertNotNull(matcher(main, lane).ride(start.north(10.0), 0.0, 60, onMain))
        assertNotNull(matcher(main, lane).ride(start.north(10.0).east(12.0), 0.0, 60, inLane))
        assertNull(matcher(main, lane).ride(start.north(10.0).east(12.0), 0.0, 60, onMain))
        assertNull(matcher().ride(start, 0.0, 60, inLane))
    }

    @Test
    fun between_two_roads_the_app_is_not_sure() {
        val main = line(start, start.north(500.0))
        val lane = line(start.east(12.0), start.north(500.0).east(12.0), road = Road.ServiceLane)
        val matcher = matcher(main, lane)
        val between = start.north(10.0).east(6.0)
        assertNull(matcher.ride(between, 0.0, 60, hole(start.north(200.0).east(12.0), road = Road.ServiceLane)))
        assertNull(matcher.match)
        assertNotNull(matcher.findAhead(position(between, 0.0), listOf(hole(start.north(200.0)))).singleOrNull())
    }

    @Test
    fun a_hole_on_a_flyover_warns_only_riders_on_it() {
        val ground = line(start, start.north(1000.0))
        val ramp = start.north(100.0)
        val flyover =
            line(
                ramp,
                ramp.north(50.0).east(10.0),
                ramp.north(300.0).east(10.0),
                ramp.north(350.0),
                start.north(900.0),
                height = RoadHeight.Raised,
            )
        val onTop = hole(start.north(700.0), height = RoadHeight.Raised, needsMatch = true)
        val below = hole(start.north(700.0), needsMatch = true)

        val under = matcher(ground, flyover)
        under.ride(start.north(10.0), 0.0, 100, onTop)
        assertNull(under.match)
        assertNull(under.ride(start.north(120.0), 0.0, 480, onTop))
        assertNotNull(under.ride(start.north(610.0), 0.0, 10, below))

        val above = matcher(ground, flyover)
        above.ride(start.north(10.0), 0.0, 100, onTop)
        above.ride(ramp.north(50.0).east(10.0), 0.0, 240, onTop)
        assertNotNull(above.ride(ramp.north(360.0), 0.0, 100, onTop))
        assertNull(above.ride(ramp.north(470.0), 0.0, 10, below))
    }

    @Test
    fun a_ride_that_starts_below_a_flyover_stays_silent_about_both() {
        val ground = line(start, start.north(1000.0))
        val flyover = line(start, start.north(1000.0), height = RoadHeight.Raised)
        val onTop = hole(start.north(500.0), height = RoadHeight.Raised, needsMatch = true)
        val matcher = matcher(ground, flyover)
        assertNull(matcher.ride(start.north(10.0), 0.0, 200, onTop))
        assertNull(matcher.ride(start.north(220.0), 0.0, 50, hole(start.north(500.0), needsMatch = true)))
        assertNotNull(matcher.ride(start.north(280.0), 0.0, 50, hole(start.north(500.0))))
    }

    @Test
    fun the_team_can_let_the_opposite_side_warn_but_never_a_crossing_road() {
        val road = line(start, start.north(1000.0))
        listOf(emptyList(), listOf(road)).forEach { lines ->
            mapOf(0 to true, 180 to true, 90 to false).forEach { (direction, warns) ->
                val found = RoadMatcher(both, lines).ride(start, 0.0, 50, hole(start.north(300.0), direction))
                assertEquals(warns, found != null, "$direction with ${lines.size} lines")
            }
        }
    }

    @Test
    fun crossing_a_road_is_not_riding_on_it() {
        val matcher = matcher(line(start, start.north(500.0)))
        matcher.ride(start.north(200.0).moved(270.0, 40.0), 90.0, 40, hole(start))
        assertNull(matcher.match)
    }

    @Test
    fun an_unknown_direction_finds_nothing_and_forgetting_starts_again() {
        val matcher = matcher(line(start, start.north(500.0)))
        val unknown = position(start, null)
        matcher.take(unknown)
        assertEquals(emptyList(), matcher.findAhead(unknown, listOf(hole(start.north(50.0)))))
        matcher.ride(start.north(10.0), 0.0, 50, hole(start))
        assertNotNull(matcher.match)
        matcher.forget()
        assertNull(matcher.match)
    }

    @Test
    fun every_direction_works_the_same() {
        (0 until 360 step 15).forEach { direction ->
            val ahead = hole(start.moved(direction.toDouble(), 200.0), direction)
            val behind = hole(start.moved(direction.toDouble(), 200.0), toDirection(direction + 180.0).toInt())
            assertEquals(150.0, matcher().ride(start, direction.toDouble(), 50, ahead)!!, 0.5)
            assertNull(matcher().ride(start, direction.toDouble(), 50, behind))
        }
    }

    @Test
    fun the_rules_come_from_the_settings() {
        assertEquals(sampleRoadRules, RoadRules.from(builtInSettings()))
    }
}
