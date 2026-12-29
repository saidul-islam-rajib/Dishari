package platform.app

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.test.runTest
import platform.app.holemap.CellPlace
import platform.app.holemap.Danger
import platform.app.holemap.HoleMap
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.holemap.Road
import platform.app.holemap.RoadHeight
import platform.app.holemap.RoadShape
import platform.app.riding.RideRules
import platform.app.riding.WarningKind
import platform.app.settings.SettingValues
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotNull
import kotlin.test.assertTrue
import kotlin.time.Instant

class ReplayTest : ScreenTest() {
    private val rules by lazy { RideRules.from(builtInSettings()) }
    private val start = Place(23.8, 90.4)

    private fun straight(metres: Double = 1500.0) = InventedRoad(start, listOf(0.0 to metres))

    private fun InventedRoad.hole(
        id: String,
        metres: Double,
        type: String = "pothole",
        height: RoadHeight = RoadHeight.Ground,
    ) = placeAt(metres).let {
        Danger(
            id,
            type,
            it.latitude,
            it.longitude,
            directionAt(metres).toInt(),
            height = height,
            needsRoadMatch =
                height != RoadHeight.Ground,
        )
    }

    private fun score(
        name: String,
        condition: String?,
        startsAt: Instant,
        lead: Double,
        mostWrong: Double = MOST_WRONG_IN_THE_DARK,
    ) {
        val city = InventedCity(3, 100, pastCrossingMetres = lead + 60)
        val result =
            Replay(
                city.road,
                rules,
                5,
                speedAt = city.speedAt,
            ).run(mapWith(city.dangers, condition), city.expected, startsAt)
        val summary =
            "$name: missed ${result.missedPerHundred} and wrong ${result.wrongPerHundred} for 100 km, " +
                "early enough ${result.shareWithLead(
                    lead,
                )}, wrong: ${result.wrong.map { it.warning.dangers }}, shortest: ${result.shortest}"
        println(summary)
        assertTrue(result.shareWithLead(lead) >= SMALLEST_SHARE, summary)
        assertTrue(result.wrongPerHundred <= mostWrong, summary)
        assertEquals(0, result.repeated, summary)
    }

    @Test
    fun day_is_early_enough_with_few_false_warnings() = score("day", null, Replay.noon, 190.0, MOST_WRONG_BY_DAY)

    @Test
    fun night_is_early_enough_with_few_false_warnings() = score("night", null, Replay.midnight, 390.0)

    @Test
    fun rain_is_early_enough_with_few_false_warnings() = score("rain", "rain", Replay.noon, 390.0)

    @Test
    fun fog_is_early_enough_with_few_false_warnings() = score("fog", "fog", Replay.noon, 390.0)

    @Test
    fun a_hole_straight_on_after_a_crossing_is_warned_before_the_rider_turns_away() {
        val road = InventedRoad(start, listOf(0.0 to 1000.0, 90.0 to 500.0))
        val past = straight(2000.0).hole("past", 1300.0)
        val heard = Replay(road, rules).run(mapWith(listOf(past)), emptyMap(), Replay.midnight).heard
        assertEquals(listOf(setOf("past")), heard.map { it.warning.dangers })
        assertTrue(heard.single().metres < 1000)
    }

    @Test
    fun a_sudden_small_hole_beside_traffic_leaves_room_to_slow_down_gently() {
        val road = straight()
        val map = mapWith(listOf(road.hole("sudden", 1000.0)))
        listOf(40, 50, 60).forEach { kmh ->
            val speed = kmh / 3.6
            val result = Replay(road, rules, kmh) { speed }.run(map, mapOf("sudden" to 1000.0))
            val lead = assertNotNull(result.leadOf("sudden"))
            val needed = speed * 4 + (speed * speed - (20 / 3.6) * (20 / 3.6)) / (2 * 1.5)
            assertTrue(lead >= needed, "$kmh km/h: $lead of $needed metres")
            assertEquals(kmh * 10 - 200.0, lead, WARNED_WITHIN_METRES, "$kmh km/h")
            assertEquals(1, result.heard.size)
        }
    }

    @Test
    fun the_five_worst_places_are_warned_or_silent_but_never_wrong() {
        val road = straight(6000.0)
        val places = listOf("a", "b", "c", "d", "e").mapIndexed { at, id -> id to 1000.0 * (at + 1) }.toMap()
        val holes =
            places.map { (id, metres) -> road.hole(id, metres) } +
                road.hole("on top", 2000.0, height = RoadHeight.Raised)
        val belowMetro = 1700.0..2100.0
        val result =
            Replay(road, rules, sky = { if (it in belowMetro) Sky(18.0, 0.3, 0.05) else Sky() })
                .run(mapWith(holes), places)
        assertEquals(emptyList(), result.wrong)
        assertEquals(emptyList(), result.missed - "b")
    }

    @Test
    fun learned_road_lines_separate_two_roads_beside_each_other() {
        val main = straight(3000.0)
        val lane = InventedRoad(start.moved(90.0, 14.0), listOf(0.0 to 3000.0))
        val places = (1..5).associate { "main $it" to it * 500.0 }
        val inLane = (1..5).associate { "lane $it" to it * 500.0 + 250 }
        val holes =
            places.map { (id, metres) -> main.hole(id, metres).copy(needsRoadMatch = true) } +
                inLane.map { (id, metres) -> lane.hole(id, metres).copy(road = Road.ServiceLane) }
        val shapes =
            listOf(
                RoadShape("main", Road.Main, RoadHeight.Ground, listOf(main.placeAt(0.0), main.placeAt(1500.0))),
                RoadShape("main on", Road.Main, RoadHeight.Ground, listOf(main.placeAt(1500.0), main.placeAt(3000.0))),
                RoadShape("lane", Road.ServiceLane, RoadHeight.Ground, listOf(lane.placeAt(0.0), lane.placeAt(3000.0))),
            )
        val map = mapWith(holes, roads = shapes)

        listOf(main to places, lane to inLane).forEach { (road, expected) ->
            val result = Replay(road, rules, 7, sky = { Sky(3.0) }).run(map, expected)
            assertEquals(emptyList(), result.wrong.map { it.warning.dangers })
            assertEquals(emptyList(), result.missed)
        }
        val unknown = Replay(main, rules, 7, sky = { Sky(3.0) }).run(mapWith(holes), places)
        assertEquals(emptyList(), unknown.heard)
    }

    @Test
    fun no_position_means_no_warning_and_it_returns_with_the_position() {
        val road = straight(3000.0)
        val places = mapOf("in the tunnel" to 1500.0, "after" to 2500.0)
        val map = mapWith(places.map { (id, metres) -> road.hole(id, metres) })
        val result =
            Replay(road, rules, sky = {
                if (it in
                    1000.0..1700.0
                ) {
                    Sky(lostShare = 1.0)
                } else {
                    Sky()
                }
            }).run(map, places)
        assertEquals(listOf("in the tunnel"), result.missed)
        assertEquals(1, result.heard.size)
    }

    @Test
    fun a_waiting_bus_and_a_slow_jam_give_no_repeat() {
        val road = straight()
        val result =
            Replay(road, rules, speedAt = { if (it in 900.0..990.0) 0.5 else 40 / 3.6 })
                .run(mapWith(listOf(road.hole("ahead", 1000.0))), mapOf("ahead" to 1000.0))
        assertEquals(listOf(WarningKind.Full), result.heard.map { it.warning.kind })
    }

    @Test
    fun the_same_ride_gives_the_same_warnings_with_and_without_internet() =
        runTest {
            val live = FakeLive()
            live.put("1190_4520", "1", "a")
            val storage = MemoryStorage()
            val settings =
                MutableStateFlow(
                    SettingValues(mapOf("hole_map.refresh_seconds" to "40", "hole_map.areas_at_once" to "9")),
                )
            val online = HoleMap(fakeServer(answer = live.answer), storage, settings, 10)
            online.refresh()
            live.failAfter = 0
            val offline = HoleMap(fakeServer(answer = live.answer), storage, settings, 10)

            val middle = CellPlace.read("1190_4520")!!.middle(0.02)
            val road = InventedRoad(middle.moved(180.0, 1000.0), listOf(0.0 to 1500.0))

            fun ride(map: MapCopy) =
                Replay(road, rules).run(map, mapOf("a" to 1000.0)).heard.map { it.warning to it.metres }

            assertEquals(1, ride(online.copy.value).size)
            assertEquals(ride(online.copy.value), ride(offline.copy.value))
        }

    private companion object {
        const val SMALLEST_SHARE = 0.9
        const val MOST_WRONG_BY_DAY = 1.0
        const val MOST_WRONG_IN_THE_DARK = 6.5
        const val WARNED_WITHIN_METRES = 30.0
    }
}
