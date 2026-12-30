package platform.app

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.io.IOException
import platform.app.holemap.Danger
import platform.app.holemap.Place
import platform.app.holemap.Road
import platform.app.holemap.RoadHeight
import platform.app.holemap.RoadLane
import platform.app.holemap.RoadLanes
import platform.app.holemap.RoadShape
import platform.app.riding.Fix
import platform.app.riding.Pass
import platform.app.riding.PassNotes
import platform.app.riding.PassResult
import platform.app.riding.PassWatch
import platform.app.riding.Position
import platform.app.riding.RideKeeper
import platform.app.riding.RideMoment
import platform.app.riding.SpeedRules
import platform.app.riding.Verdict
import platform.app.riding.Warning
import platform.app.riding.WarningKind
import platform.app.riding.summarize
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

class PassTest : ScreenTest() {
    private val start = Place(23.8, 90.4)
    private val storage = MemoryStorage()
    private var elapsed = Duration.ZERO
    private val clock =
        object : Clock {
            override fun now() = Replay.noon + elapsed
        }

    private fun danger(
        id: String,
        metres: Double,
        right: Double = 0.0,
        direction: Int? = 0,
        type: String = "pothole",
        lane: RoadLane? = null,
        road: Road = Road.Main,
    ) = start.moved(0.0, metres).moved(90.0, right).let {
        Danger(id, type, it.latitude, it.longitude, direction, lane, road)
    }

    private fun ride(
        dangers: List<Danger>,
        settings: Map<String, String> = emptyMap(),
        muted: Set<String> = emptySet(),
        until: Double = 1100.0,
        from: Double = 0.0,
        lostFrom: Double = Double.MAX_VALUE,
        roads: List<RoadShape> = emptyList(),
        ends: Boolean = false,
    ): Map<String, PassResult> {
        val passes = mutableListOf<Pass>()
        val keeper =
            RideKeeper(
                MutableStateFlow(builtInSettings(settings)),
                MutableStateFlow(mapWith(dangers, roads = roads)),
                MemoryStorage(),
                { elapsed },
                clock,
                { muted },
                onPass = passes::addAll,
            )
        keeper.start()
        var metres = from

        while (metres < until) {
            if (elapsed.inWholeMilliseconds % 1000 == 0L && metres < lostFrom) {
                val place = start.moved(0.0, metres).moved(90.0, 3.0)
                keeper.take(Fix(place, 0.5, elapsed, 10.0, 0.5, 0.0, 1.0))
            }
            keeper.check()
            elapsed += 250.milliseconds
            metres += 2.5
        }
        if (ends) keeper.stop()
        assertEquals(passes.size, passes.map { it.dangerId }.toSet().size)
        return passes.associate { it.dangerId to it.result }
    }

    @Test
    fun every_passed_danger_has_one_result_with_its_reason() {
        val line =
            RoadShape(
                "line",
                Road.Main,
                RoadHeight.Ground,
                listOf(start, start.moved(0.0, 2000.0)),
                RoadLanes(3, 3.0, 100),
            )
        val dangers =
            listOf(
                danger("warned", 600.0, 3.0, lane = RoadLane.Right),
                danger("lane", 700.0, -3.0, lane = RoadLane.Left),
                danger("opposite", 800.0, 8.0, direction = 180),
                danger("service", 850.0, 12.0, road = Road.ServiceLane),
                danger("muted", 900.0, 3.0, type = "speed_breaker"),
                danger("far", 950.0, 200.0),
                danger("ahead", 1090.0, 3.0),
            )
        assertEquals(
            mapOf(
                "warned" to PassResult.Warned,
                "lane" to PassResult.OtherLane,
                "opposite" to PassResult.OppositeSide,
                "service" to PassResult.OtherRoad,
                "muted" to PassResult.Muted,
            ),
            ride(dangers, muted = setOf("speed_breaker"), roads = listOf(line)),
        )
    }

    @Test
    fun a_late_vibration_a_silent_late_danger_and_a_lost_position_are_told_apart() {
        val near = listOf(danger("near", 45.0, 3.0))
        assertEquals(mapOf("near" to PassResult.WarnedLate), ride(near, from = 10.0, until = 200.0))
        val silent = mapOf("warning.late_vibration" to "false")
        assertEquals(mapOf("near" to PassResult.NotGiven), ride(near, silent, from = 10.0, until = 200.0))
        val unsure = PassWatch(25.0, SpeedRules(300.0, 20.0))
        val moment = RideMoment(Position(start, 10.0, 0.0, 40.0, false, 0.seconds))
        assertEquals(emptyList(), unsure.take(moment, listOf(danger("h", 5.0)), { false }, Replay.noon))
        assertEquals(listOf(PassResult.PositionUnsure), unsure.finish().map { it.result })
        assertEquals(emptyList(), unsure.finish())
    }

    @Test
    fun a_ride_that_ends_beside_a_danger_still_notes_it() {
        val dangers = listOf(danger("last", 300.0, 3.0))
        assertEquals(emptyMap(), ride(dangers, until = 295.0))
        assertEquals(mapOf("last" to PassResult.Warned), ride(dangers, until = 295.0, ends = true))
    }

    @Test
    fun standing_beside_a_danger_is_one_pass_and_a_second_lap_is_another() {
        val watch = PassWatch(25.0, SpeedRules(300.0, 20.0))
        val hole = listOf(danger("h", 0.0))

        fun at(
            metres: Double,
            warns: Boolean = false,
        ) = watch
            .take(
                RideMoment(
                    Position(start.moved(0.0, metres), 10.0, 0.0, 3.0, true, 0.seconds),
                    Warning("pothole", false, WarningKind.Full, 0.0, setOf("h")).takeIf { warns },
                ),
                hole,
                { false },
                Replay.noon,
            ).map { it.result }

        assertEquals(emptyList(), listOf(-200.0, -20.0, 20.0, 30.0, 10.0, 49.0).flatMap { at(it, it == -200.0) })
        assertEquals(listOf(PassResult.Warned), at(60.0))
        assertEquals(emptyList(), at(26.0))
        assertEquals(emptyList(), at(5.0))
        assertEquals(listOf(PassResult.OtherRoad), at(-60.0))
        assertEquals(emptyList(), watch.take(RideMoment(null), hole, { false }, Replay.noon))
    }

    private fun notes(
        settings: Map<String, String> = emptyMap(),
        storage: Storage = this.storage,
    ) = PassNotes(storage, MutableStateFlow(builtInSettings(settings)), clock)

    private fun pass(id: Int) = Pass("$id", "pothole", Replay.noon, PassResult.entries[id % 2])

    @Test
    fun the_notes_stay_on_the_phone_and_a_continued_ride_goes_on() {
        notes().note(listOf(pass(0)))
        assertEquals(emptyList(), notes().rides.value)
        notes().run {
            begin()
            note(listOf(pass(0), pass(1)))
            note(emptyList())
        }
        notes().note(listOf(pass(2)))
        val ride = notes().rides.value.single()
        assertEquals(listOf("0", "1", "2"), ride.passes.map { it.dangerId })
        assertEquals(2, ride.count(PassResult.Warned))
        assertEquals(0, ride.count(PassResult.OtherLane))
    }

    @Test
    fun every_pass_is_counted_once_and_an_unchecked_warning_is_never_right() {
        val notes = notes()
        notes.judge(setOf("0"), Verdict.Right)
        notes.begin()
        notes.note(PassResult.entries.mapIndexed { at, result -> Pass("$at", "pothole", Replay.noon, result) })
        val before =
            notes.rides.value
                .single()
                .summarize()
        assertEquals(listOf(0, 0, 2, 2), listOf(before.right, before.wrong, before.unchecked, before.missed))
        assertEquals(PassResult.entries.size, before.warnings + before.missed + before.silent.values.sum())
        assertEquals(1, before.silent[PassResult.Muted])
        assertEquals(3, before.rightlySilent)

        notes.judge(setOf("0"), Verdict.Right)
        notes.judge(setOf("1", "missing"), Verdict.Wrong)
        val after =
            notes()
                .rides.value
                .single()
                .summarize()
        assertEquals(listOf(1, 1, 0), listOf(after.right, after.wrong, after.unchecked))
        assertEquals(before.silent, after.silent)
    }

    @Test
    fun old_rides_and_too_many_notes_leave_first_and_empty_rides_are_not_kept() {
        val notes = notes(mapOf("passes.rides_kept" to "2", "passes.most_in_a_ride" to "3"))
        repeat(3) { ride ->
            notes.begin()
            notes.begin()
            notes.note((0..4).map { pass(ride * 10 + it) })
        }
        val expected = listOf(listOf("12", "13", "14"), listOf("22", "23", "24"))
        assertEquals(expected, notes.rides.value.map { ride -> ride.passes.map { it.dangerId } })
        assertEquals(expected, notes().rides.value.map { ride -> ride.passes.map { it.dangerId } })
    }

    @Test
    fun a_full_phone_never_stops_the_ride() {
        val full =
            object : Storage {
                override fun read(name: String): String? = null

                override fun write(
                    name: String,
                    value: String?,
                ) = throw IOException("full")
            }
        val notes = notes(storage = full)
        notes.begin()
        notes.note(listOf(pass(0)))
        assertTrue(
            notes.rides.value
                .single()
                .passes.size == 1,
        )
    }
}
