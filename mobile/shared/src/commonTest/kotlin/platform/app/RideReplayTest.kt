package platform.app

import platform.app.collecting.SentPoint
import platform.app.files.tolerantJson
import platform.app.holemap.Cell
import platform.app.holemap.MapCopy
import platform.app.holemap.SavedMap
import platform.app.replaying.DamagedRide
import platform.app.replaying.ReplayMap
import platform.app.replaying.ReplayedWarning
import platform.app.replaying.RideReplay
import platform.app.replaying.SavedRide
import platform.app.riding.PassResult
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertTrue

private const val WARNINGS = "-warnings"

class RideReplayTest : ScreenTest() {
    private val replay = RideReplay(builtInSettings().all)
    private val straight = SavedRide.read(phoneSamples.getValue("replay-straight"))

    @Test
    fun every_saved_ride_gives_the_same_warnings_as_before() =
        phoneSamples.keys.filter { it.startsWith("replay-") && !it.endsWith(WARNINGS) }.forEach { name ->
            val before =
                tolerantJson.decodeFromString<List<ReplayedWarning>>(phoneSamples.getValue(name + WARNINGS))
            assertEquals(before, replay.run(SavedRide.read(phoneSamples.getValue(name))).warnings, name)
        }

    @Test
    fun a_ride_written_and_read_again_gives_the_same_result() {
        val first = replay.run(straight)
        assertEquals(first, replay.run(straight))
        assertEquals(first, replay.run(SavedRide.read(straight.write())))
        assertEquals(
            mapOf(
                "straight on" to PassResult.Warned,
                "other side" to PassResult.OppositeSide,
                "muted" to PassResult.Muted,
                "last" to PassResult.Warned,
            ),
            first.passes.passes.associate { it.dangerId to it.result },
        )
    }

    @Test
    fun settings_from_the_time_of_the_ride_win_and_missing_or_broken_ones_are_todays() {
        val silent = straight.copy(settings = mapOf("warning.distances" to "broken", "gone.setting" to "7"))
        assertEquals(replay.run(straight), replay.run(silent.copy(settings = mapOf("gone.setting" to "7"))))
        val slower = straight.copy(settings = mapOf("warning.check_seconds" to "2"))
        assertTrue(replay.run(slower).warnings.all { it.atMs % 2000 == 0L })
        assertEquals(emptyList(), replay.run(straight.copy(map = ReplayMap())).warnings)
    }

    @Test
    fun a_damaged_ride_is_refused_with_its_reason() {
        val points = straight.points

        fun reasonOf(damaged: List<SentPoint>) =
            assertFailsWith<DamagedRide> { straight.copy(points = damaged).check() }.message

        assertEquals("points", reasonOf(emptyList()))
        assertEquals("points", reasonOf(points.take(1)))
        assertEquals("times", reasonOf(points.map { it.copy(atMs = it.atMs - 1) }))
        assertEquals("times", reasonOf(points.map { it.copy(atMs = it.atMs + 86_400_000) }))
        assertEquals(
            "order",
            reasonOf(points.reversed().map { it.copy(atMs = it.atMs + 1) }.let { it.drop(1) + it[0] }),
        )
        assertEquals("places", reasonOf(points.map { it.copy(latitude = 91.0) }))
        assertEquals("places", reasonOf(points.map { it.copy(accuracyMetres = -1.0) }))
        listOf("", "{", "[]", straight.write().dropLast(40)).forEach {
            assertEquals("form", assertFailsWith<DamagedRide> { SavedRide.read(it) }.message)
        }
        assertFailsWith<DamagedRide> { replay.run(straight.copy(points = emptyList())) }
    }

    @Test
    fun only_the_map_around_the_route_is_kept() {
        val index = straight.map.index!!
        val cells = listOf("1190_4520", "1191_4521", "1190_4523").associateWith { Cell(it, "1", emptyList()) }
        val map = MapCopy(SavedMap(index = index, types = straight.map.types), cells)
        assertEquals(
            setOf("1190_4520", "1191_4521"),
            ReplayMap
                .around(straight.points, map)
                .cells
                .map { it.key }
                .toSet(),
        )
        assertEquals(ReplayMap(), ReplayMap.around(straight.points, MapCopy()))
    }
}
