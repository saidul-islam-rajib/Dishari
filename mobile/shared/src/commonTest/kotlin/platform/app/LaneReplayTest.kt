package platform.app

import platform.app.holemap.Danger
import platform.app.holemap.Place
import platform.app.holemap.Road
import platform.app.holemap.RoadHeight
import platform.app.holemap.RoadLane
import platform.app.holemap.RoadLanes
import platform.app.holemap.RoadShape
import platform.app.riding.RideRules
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

class LaneReplayTest : ScreenTest() {
    private val rules by lazy { RideRules.from(builtInSettings()) }
    private val road = InventedRoad(Place(23.8, 90.4), listOf(0.0 to 30_500.0))
    private val rightOf = mapOf(RoadLane.Left to -3.0, RoadLane.Middle to 0.0, RoadLane.Right to 3.0)
    private val lanes = RoadLane.entries
    private val clear = Sky(0.4, jumpShare = 0.0, directionError = 1.0, directionAccuracy = 1.0)
    private val holes = (1..60).associate { "$it" to it * 500.0 }

    private fun laneOf(id: String) = lanes[id.toInt() % lanes.size]

    private val map =
        mapWith(
            holes.map { (id, metres) ->
                val place = road.placeAt(metres).moved(90.0, rightOf.getValue(laneOf(id)))
                Danger(id, "pothole", place.latitude, place.longitude, 0, laneOf(id))
            },
            roads =
                listOf(
                    RoadShape(
                        "line",
                        Road.Main,
                        RoadHeight.Ground,
                        listOf(road.placeAt(0.0), road.placeAt(road.length)),
                        RoadLanes(lanes.size, 3.0, 100),
                    ),
                ),
        )

    private class Score(
        val own: ReplayResult,
        val all: ReplayResult,
        holes: Int,
    ) {
        private val heard =
            own.heard
                .flatMap { it.warning.dangers }
                .toSet()
                .size
        val silent = holes - heard
    }

    private fun ride(
        sky: Sky,
        rules: RideRules = this.rules,
        shift: Double = 0.0,
        laneAt: (Double) -> RoadLane,
    ): Score {
        val own = holes.filter { (id, metres) -> laneAt(metres) == laneOf(id) }
        val replay = Replay(road, rules, 11, { sky }, { rightOf.getValue(laneAt(it)) + shift })
        val score = Score(replay.run(map, own), replay.run(map, holes), holes.size)
        println(
            "lane with ${sky.errorMetres} m: silent ${score.silent}, own missed ${score.own.missed}, any missed ${score.all.missed}",
        )
        return score
    }

    @Test
    fun an_unclear_lane_misses_no_hole_on_the_riders_side() =
        listOf(3.0, 5.0, 10.0).forEach { error ->
            lanes.forEach { lane ->
                assertEquals(emptyList(), ride(Sky(error)) { lane }.all.missed, "$lane with $error m")
            }
        }

    @Test
    fun a_clear_lane_is_silent_for_others_and_misses_no_hole_of_its_own() =
        lanes.forEach { lane ->
            val score = ride(clear) { lane }
            assertEquals(emptyList(), score.own.missed, "$lane")
            if (lane != RoadLane.Middle) assertTrue(score.silent >= 36, "$lane: ${score.silent}")
        }

    @Test
    fun a_rider_who_changes_lanes_is_warned_of_every_hole_in_the_lane_of_the_moment() {
        val score = ride(clear) { metres -> lanes[((metres + 200) / 1250).toInt() % lanes.size] }
        assertEquals(emptyList(), score.own.missed)
        assertTrue(score.silent > 0)
    }

    @Test
    fun trusting_the_likeliest_lane_misses_holes_when_the_position_is_shifted_for_long() {
        val trusting = rules.copy(lane = rules.lane.copy(warnsWhenUnsure = false))
        val shifted = Sky(3.0, jumpShare = 0.0)
        assertTrue(ride(shifted, trusting, shift = 4.0) { RoadLane.Left }.own.missed.isNotEmpty())
        assertEquals(emptyList(), ride(shifted, shift = 4.0) { RoadLane.Left }.own.missed)
        assertTrue(rules.lane.warnsWhenUnsure)
    }
}
