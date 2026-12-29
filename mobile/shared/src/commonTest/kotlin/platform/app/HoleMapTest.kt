package platform.app

import io.ktor.client.engine.mock.MockRequestHandleScope
import io.ktor.client.request.HttpRequestData
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.connection.ServerRefusal
import platform.app.holemap.CellPlace
import platform.app.holemap.Coverage
import platform.app.holemap.HoleMap
import platform.app.holemap.Place
import platform.app.holemap.Road
import platform.app.holemap.surrounds
import platform.app.settings.SettingValues
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Instant

private val start = Instant.parse("2027-01-01T06:00:00Z")

class FakeLive {
    val cells = mutableMapOf<String, Pair<String, List<String>>>()
    val asked = mutableListOf<String>()
    var isTypeOn = true
    var conditions = "[]"
    var extra = ""
    var failAfter = Int.MAX_VALUE
    var beforeCells: () -> Unit = {}

    fun put(
        key: String,
        version: String,
        vararg ids: String,
    ) {
        cells[key] = version to ids.toList()
    }

    val answer: Answer = { reply(it) }

    private val tag get() = "\"${(cells.toString() + isTypeOn + conditions).hashCode()}\""

    private fun MockRequestHandleScope.reply(request: HttpRequestData) =
        when (val path = request.url.encodedPath.removePrefix("/api/live/")) {
            "hole-map" -> {
                spend(path)
                if (request.headers["If-None-Match"] == tag) {
                    json("", HttpStatusCode.NotModified)
                } else {
                    json(describeIndex(), tag = tag)
                }
            }

            "danger-types" -> {
                spend(path)
                json("""[{ "key": "pothole", "on": $isTypeOn, "canBeMuted": false, "placed": true, "texts": {} }]""")
            }

            else -> {
                val keys = request.url.parameters["keys"].orEmpty()
                spend(keys)
                beforeCells()
                json(keys.split(",").filter { it in cells }.joinToString(",", "[", "]", transform = ::describeCell))
            }
        }

    private fun spend(what: String) {
        asked += what
        if (failAfter-- <= 0) throw IOException("lost")
    }

    private fun describeIndex() =
        """{ "cellDegrees": 0.02, "types": "$isTypeOn", "conditions": $conditions,
            "area": [{ "latitude": 23, "longitude": 90 }, { "latitude": 24, "longitude": 90 },
                { "latitude": 24, "longitude": 91 }, { "latitude": 23, "longitude": 91 }],
            "cells": [${cells.map { """{ "key": "${it.key}", "version": "${it.value.first}" }""" }.joinToString()}] }"""

    private fun describeCell(key: String): String {
        val (version, ids) = cells.getValue(key)
        val place = CellPlace.read(key)!!.middle(0.02)
        val dangers =
            ids.joinToString {
                """{ "id": "$it", "type": "pothole", "latitude": ${place.latitude},
                    "longitude": ${place.longitude} $extra }"""
            }
        return """{ "key": "$key", "version": "$version", "dangers": [$dangers] }"""
    }
}

private class FullStorage(
    private val inner: Storage = MemoryStorage(),
) : Storage by inner {
    var isFull = false

    override fun write(
        name: String,
        value: String?,
    ) {
        if (isFull && value != null) throw IOException("no space left")
        inner.write(name, value)
    }
}

@OptIn(ExperimentalCoroutinesApi::class)
class HoleMapTest {
    private val live = FakeLive()
    private var now = start
    private val clock =
        object : Clock {
            override fun now() = now
        }
    private val settings =
        MutableStateFlow(SettingValues(mapOf("hole_map.refresh_seconds" to "40", "hole_map.areas_at_once" to "1")))

    private fun open(storage: Storage = MemoryStorage()) =
        HoleMap(fakeServer(answer = live.answer), storage, settings, 10, clock)

    private fun HoleMap.ids() =
        copy.value.dangers
            .map { it.id }
            .toSet()

    @Test
    fun the_map_is_there_after_a_restart_without_internet() =
        runTest {
            live.put("1190_4520", "v1", "a", "b")
            live.put("1191_4520", "v1", "c")
            val storage = MemoryStorage()
            open(storage).refresh()
            live.failAfter = 0

            val later = open(storage)

            assertEquals(setOf("a", "b", "c"), later.ids())
            assertEquals(start, later.copy.value.updatedAt)
            assertFailsWith<ServerRefusal> { later.refresh() }
            assertEquals(setOf("a", "b", "c"), later.ids())
        }

    @Test
    fun only_changed_areas_are_downloaded_again() =
        runTest {
            live.put("1190_4520", "v1", "a")
            live.put("1191_4520", "v1", "b")
            live.put("1192_4520", "v1", "c")
            val storage = MemoryStorage()
            val map = open(storage)
            map.refresh()
            live.asked.clear()
            now = Instant.parse("2027-01-01T07:00:00Z")

            map.refresh()
            assertEquals(listOf("hole-map"), live.asked)
            assertEquals(now, map.copy.value.updatedAt)

            live.asked.clear()
            live.put("1191_4520", "v2", "d")
            live.cells.remove("1192_4520")
            map.refresh()

            assertEquals(listOf("hole-map", "1191_4520"), live.asked)
            assertEquals(setOf("a", "d"), map.ids())
            assertNull(storage.read("area.1191_4520.v1"))
            assertNull(storage.read("area.1192_4520.v1"))
        }

    @Test
    fun the_nearest_areas_come_first() =
        runTest {
            listOf("1185_4520", "1190_4520", "1187_4520").forEach { live.put(it, "v1", it) }

            open().refresh(CellPlace(1191, 4520).middle(0.02))

            assertEquals(listOf("1190_4520", "1187_4520", "1185_4520"), live.asked.drop(2))
        }

    @Test
    fun an_update_that_is_cut_keeps_the_old_map_and_goes_on_where_it_stopped() =
        runTest {
            val storage = MemoryStorage()
            live.put("1190_4520", "v1", "a")
            live.put("1191_4520", "v1", "b")
            open(storage).refresh()
            live.put("1190_4520", "v2", "a2")
            live.put("1191_4520", "v2", "b2")
            live.put("1192_4520", "v1", "c")
            live.failAfter = 2
            val map = open(storage)
            assertFailsWith<ServerRefusal> { map.refresh(CellPlace(1190, 4520).middle(0.02)) }
            assertEquals(setOf("a", "b"), map.ids())

            live.failAfter = Int.MAX_VALUE
            live.asked.clear()
            val later = open(storage)
            assertEquals(setOf("a", "b"), later.ids())
            later.refresh()

            assertEquals(listOf("hole-map", "1191_4520", "1192_4520"), live.asked)
            assertEquals(setOf("a2", "b2", "c"), later.ids())
        }

    @Test
    fun a_first_download_warns_as_soon_as_an_area_is_there() =
        runTest {
            live.put("1190_4520", "v1", "a")
            live.put("1191_4520", "v1", "b")
            live.failAfter = 3
            val map = open()
            assertEquals(Coverage.NotSaved, map.copy.value.coverageAt(Place(23.81, 90.41)))

            assertFailsWith<ServerRefusal> { map.refresh() }

            assertEquals(setOf("a"), map.ids())
            assertEquals(Coverage.Saved, map.copy.value.coverageAt(Place(23.81, 90.41)))
            assertEquals(Coverage.NotSaved, map.copy.value.coverageAt(Place(23.83, 90.41)))
            assertEquals(Coverage.Saved, map.copy.value.coverageAt(Place(23.5, 90.41)))
            assertEquals(Coverage.OutsideArea, map.copy.value.coverageAt(Place(22.9, 90.41)))
            assertNull(map.copy.value.updatedAt)
        }

    @Test
    fun a_damaged_area_is_downloaded_again() =
        runTest {
            live.put("1190_4520", "v1", "a")
            live.put("1191_4520", "v1", "b")
            val storage = MemoryStorage()
            open(storage).refresh()
            storage.write("area.1190_4520.v1", "{ broken")
            live.asked.clear()

            val map = open(storage)
            assertEquals(setOf("b"), map.ids())
            map.refresh()

            assertEquals(listOf("hole-map", "1190_4520"), live.asked)
            assertEquals(setOf("a", "b"), map.ids())
        }

    @Test
    fun a_damaged_list_starts_from_nothing() =
        runTest {
            live.put("1190_4520", "v1", "a")
            val storage = MemoryStorage()
            open(storage).refresh()
            storage.write("map", "{ broken")

            val map = open(storage)
            assertEquals(emptySet(), map.ids())
            map.refresh()
            assertEquals(setOf("a"), map.ids())
        }

    @Test
    fun a_full_phone_uses_the_new_map_and_says_that_it_is_not_kept() =
        runTest {
            live.put("1190_4520", "v1", "a")
            val storage = FullStorage()
            val map = open(storage)
            map.refresh()
            assertTrue(map.isKept.value)
            storage.isFull = true
            live.put("1190_4520", "v2", "b")

            map.refresh()

            assertEquals(setOf("b"), map.ids())
            assertFalse(map.isKept.value)
            storage.isFull = false
            val later = open(storage)
            later.refresh()
            assertEquals(setOf("b"), later.ids())
        }

    @Test
    fun a_switched_off_type_stops_before_the_areas_arrive() =
        runTest {
            live.put("1190_4520", "v1", "a")
            val map = open()
            map.refresh()
            live.isTypeOn = false
            live.cells["1190_4520"] = "v2" to emptyList()
            live.failAfter = 2

            assertFailsWith<ServerRefusal> { map.refresh() }

            assertEquals(emptySet(), map.ids())
        }

    @Test
    fun an_area_that_changes_during_the_download_is_not_missed() =
        runTest {
            live.put("1190_4520", "v1", "a")
            live.put("1191_4520", "v1", "b")
            var isChanged = false
            live.beforeCells = {
                if (!isChanged) {
                    isChanged = true
                    live.put("1190_4520", "v2", "a2")
                    live.cells.remove("1191_4520")
                }
            }
            val map = open()

            map.refresh()

            assertEquals(setOf("a2"), map.ids())
            live.asked.clear()
            map.refresh()
            assertEquals(listOf("hole-map"), live.asked)
        }

    @Test
    fun ended_dangers_and_conditions_stop_without_internet() =
        runTest {
            live.put("1190_4520", "v1", "a")
            live.extra = """, "endsAt": "2027-01-01T07:00:00Z", "road": "Underwater" """
            live.conditions = """[{ "key": "rain", "endsAt": "2027-01-01T08:00:00Z" }]"""
            val map = open()
            map.refresh()
            val copy = map.copy.value

            assertEquals(Road.Main, copy.activeDangers(start).single().road)
            assertEquals(setOf("rain"), copy.activeConditions(start))
            assertEquals(emptyList(), copy.activeDangers(Instant.parse("2027-01-01T07:00:00Z")))
            assertEquals(emptySet(), copy.activeConditions(Instant.parse("2027-01-01T08:00:00Z")))
        }

    @Test
    fun the_map_stays_fresh_and_returns_soon_after_a_lost_connection() =
        runTest {
            live.put("1190_4520", "v1", "a")
            live.failAfter = 0
            val map = open()
            val work = backgroundScope.launch { map.keepFresh { null } }
            runCurrent()
            assertEquals(emptySet(), map.ids())

            live.failAfter = Int.MAX_VALUE
            advanceTimeBy(10_001)
            assertEquals(setOf("a"), map.ids())

            live.put("1190_4520", "v2", "b")
            advanceTimeBy(39_000)
            assertEquals(setOf("a"), map.ids())
            advanceTimeBy(1_001)
            assertEquals(setOf("b"), map.ids())
            work.cancel()
        }

    @Test
    fun areas_have_the_same_names_as_on_the_server() {
        assertEquals("1190_4520", CellPlace.of(Place(23.8, 90.4), 0.02).key)
        assertEquals("1189_4519", CellPlace.of(Place(23.799999, 90.399999), 0.02).key)
        assertEquals("-1_-1", CellPlace.of(Place(-0.001, -0.001), 0.02).key)
        assertNull(CellPlace.read("a_1"))
        assertNull(CellPlace.read("1"))
    }

    @Test
    fun an_area_with_a_corner_inside_is_read_right() {
        val bent = listOf(Place(0.0, 0.0), Place(0.0, 4.0), Place(4.0, 4.0), Place(1.0, 2.0), Place(4.0, 0.0))
        assertTrue(bent.surrounds(Place(0.5, 2.0)))
        assertTrue(bent.surrounds(Place(3.0, 0.5)))
        assertFalse(bent.surrounds(Place(3.0, 2.0)))
        assertFalse(bent.surrounds(Place(2.0, 5.0)))
        assertFalse(emptyList<Place>().surrounds(Place(0.0, 0.0)))
    }
}
