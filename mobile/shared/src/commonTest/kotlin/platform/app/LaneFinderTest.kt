package platform.app

import platform.app.holemap.Danger
import platform.app.holemap.Place
import platform.app.holemap.Road
import platform.app.holemap.RoadHeight
import platform.app.holemap.RoadLane
import platform.app.holemap.RoadLanes
import platform.app.holemap.RoadLine
import platform.app.holemap.RoadShape
import platform.app.riding.Ahead
import platform.app.riding.Fix
import platform.app.riding.LaneFinder
import platform.app.riding.LaneRules
import platform.app.riding.Position
import platform.app.riding.Ride
import platform.app.riding.RideRules
import platform.app.riding.RoadMatch
import platform.app.riding.shareBelow
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.seconds

private val sampleLaneRules = LaneRules(true, 0.95, 0.5, 3.seconds, 3.0, true)

class LaneFinderTest : ScreenTest() {
    private val start = Place(23.8, 90.4)

    private fun line(
        lanes: RoadLanes?,
        id: String = "line",
    ) = RoadLine(RoadShape(id, Road.Main, RoadHeight.Ground, listOf(start, start.moved(0.0, 2000.0)), lanes))

    private fun match(
        lanes: RoadLanes?,
        right: Double = 0.0,
        isAgainst: Boolean = false,
    ) = RoadMatch(line(lanes), 100.0, isAgainst, right)

    private fun position(
        error: Double,
        second: Int = 0,
    ) = Position(start, 11.0, 0.0, 0.3, true, second.seconds, error)

    private fun ahead(
        lane: RoadLane?,
        lineId: String? = "line",
    ) = Ahead(Danger("h", "pothole", start.latitude, start.longitude, 0, lane), 200.0, lineId)

    private fun isSilent(
        lane: RoadLane?,
        right: Double,
        error: Double = 0.5,
        count: Int = 3,
        rules: LaneRules = sampleLaneRules,
        lineId: String? = "line",
    ): Boolean {
        val match = match(RoadLanes(count, 3.0, 100), right)
        val finder = LaneFinder(rules)
        return finder.isInOtherLane(ahead(lane, lineId), match, finder.find(match, position(error)))
    }

    @Test
    fun the_curve_matches_known_values() {
        mapOf(0.0 to 0.5, 1.0 to 0.841345, -1.0 to 0.158655, 1.96 to 0.975002, -3.0 to 0.00135, 40.0 to 1.0)
            .forEach { (value, share) -> assertEquals(share, shareBelow(value), 0.000001, "$value") }
    }

    @Test
    fun a_sure_phone_is_silent_only_for_another_lane() {
        assertTrue(isSilent(RoadLane.Left, right = 3.0))
        assertTrue(isSilent(RoadLane.Middle, right = 3.0))
        assertFalse(isSilent(RoadLane.Right, right = 3.0))
        assertFalse(isSilent(RoadLane.Left, right = -3.0))
        assertTrue(isSilent(RoadLane.Right, right = 0.0))
    }

    @Test
    fun an_unsure_phone_warns_for_every_lane() {
        RoadLane.entries.forEach { lane -> assertFalse(isSilent(lane, right = 3.0, error = 5.0), "$lane") }
        assertFalse(isSilent(RoadLane.Middle, right = 1.6))
        assertFalse(isSilent(RoadLane.Right, right = 1.4))
    }

    @Test
    fun a_sure_lane_is_kept_through_a_short_doubt_and_forgotten_after_a_change() {
        val finder = LaneFinder(sampleLaneRules)
        val lanes = RoadLanes(3, 3.0, 100)

        fun sureLane(
            right: Double,
            error: Double = 0.5,
            second: Int = 0,
            lineId: String = "line",
        ) = finder.find(RoadMatch(line(lanes, lineId), 100.0, false, right), position(error, second))?.sureLane

        assertNull(sureLane(1.7))
        assertEquals(2, sureLane(3.0))
        assertEquals(2, sureLane(1.7))
        assertNull(sureLane(1.7, lineId = "next"))
        assertEquals(2, sureLane(3.0))
        assertNull(sureLane(1.3))
        assertEquals(1, sureLane(0.0))
        assertEquals(1, sureLane(1.0, error = 6.0, second = 3))
        assertNull(sureLane(1.0, error = 6.0, second = 4))
        assertNull(sureLane(12.0))
    }

    @Test
    fun a_far_lane_is_ruled_out_before_a_near_one() {
        assertTrue(isSilent(RoadLane.Left, right = 3.0, error = 1.5))
        assertFalse(isSilent(RoadLane.Middle, right = 3.0, error = 1.5))
    }

    @Test
    fun an_unknown_lane_and_a_lane_the_road_does_not_have_warn() {
        assertFalse(isSilent(null, right = 3.0))
        assertFalse(isSilent(RoadLane.Middle, right = 1.5, count = 2))
        assertFalse(isSilent(RoadLane.Left, right = 0.0, count = 1))
        assertFalse(isSilent(RoadLane.Right, right = 0.0, count = 1))
        assertFalse(isSilent(RoadLane.Left, right = 3.0, lineId = "next"))
        assertFalse(isSilent(RoadLane.Left, right = 3.0, lineId = null))
    }

    @Test
    fun the_team_can_switch_it_off_ask_for_certainty_or_trust_the_likeliest_lane() {
        assertFalse(isSilent(RoadLane.Left, right = 3.0, rules = sampleLaneRules.copy(isOn = false)))
        assertFalse(isSilent(RoadLane.Left, right = 3.0, rules = sampleLaneRules.copy(sureShare = 1.0)))
        val trusting = sampleLaneRules.copy(warnsWhenUnsure = false)
        assertTrue(isSilent(RoadLane.Left, right = 3.0, error = 5.0, rules = trusting))
        assertFalse(isSilent(RoadLane.Right, right = 3.0, error = 5.0, rules = trusting))
        assertFalse(isSilent(null, right = 3.0, error = 5.0, rules = trusting))
    }

    @Test
    fun no_lane_is_found_without_lanes_against_the_line_or_off_the_road() {
        val finder = LaneFinder(sampleLaneRules)
        assertNull(finder.find(null, position(1.0)))
        assertNull(finder.find(match(null), position(1.0)))
        assertNull(finder.find(match(RoadLanes(0, 3.0, 1)), position(1.0)))
        assertNull(finder.find(match(RoadLanes(3, 0.0, 1)), position(1.0)))
        assertNull(finder.find(match(RoadLanes(3, 3.0, 1), isAgainst = true), position(1.0)))
        assertNull(finder.find(match(RoadLanes(3, 3.0, 100), right = 12.0), position(1.0)))
    }

    @Test
    fun a_line_taught_by_more_rides_makes_the_phone_surer() {
        val finder = LaneFinder(sampleLaneRules)
        val shares =
            listOf(0, 1, 9, 100).map { rides ->
                assertNotNull(finder.find(match(RoadLanes(3, 3.0, rides), right = 3.0), position(0.5))).shares.last()
            }
        assertEquals(shares.sorted(), shares)
        assertTrue(shares.last() > 0.95 && shares.first() < 0.8, "$shares")
    }

    @Test
    fun the_rules_come_from_the_settings() = assertEquals(sampleLaneRules, LaneRules.from(builtInSettings()))

    @Test
    fun a_hole_in_the_next_lane_is_silent_until_the_rider_moves_there() {
        fun ride(changesAt: Int?): List<Double> {
            val road = line(RoadLanes(3, 3.0, 100))
            val hole = start.moved(0.0, 1000.0).moved(90.0, -3.0)
            val map =
                mapWith(
                    listOf(Danger("h", "pothole", hole.latitude, hole.longitude, 0, RoadLane.Left)),
                    roads = listOf(road.shape),
                )
            val ride = Ride(RideRules.from(builtInSettings()))
            return (0..95).mapNotNull { second ->
                val metres = second * 10.0
                val right = if (changesAt != null && second >= changesAt) -3.0 else 3.0
                ride.take(
                    Fix(start.moved(0.0, metres).moved(90.0, right), 0.5, second.seconds, 10.0, 0.5, 0.0, 1.0),
                )
                val moment = ride.check(second.seconds, Replay.noon, map)
                assertTrue(moment.warning == null || moment.view.inOtherLanes.isEmpty())
                moment.warning?.let { 1000 - metres }
            }
        }
        assertEquals(emptyList(), ride(changesAt = null))
        assertTrue(ride(changesAt = 5).single() in 195.0..225.0)
        assertTrue(ride(changesAt = 90).single() in 60.0..100.0)
    }
}
