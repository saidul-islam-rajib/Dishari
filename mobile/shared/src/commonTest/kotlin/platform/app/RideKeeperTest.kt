package platform.app

import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.holemap.Danger
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.RideKeeper
import platform.app.riding.RideState
import platform.app.riding.Warning
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

@OptIn(ExperimentalCoroutinesApi::class)
class RideKeeperTest : ScreenTest() {
    private val start = Place(23.8, 90.4)
    private val settings by lazy { MutableStateFlow(builtInSettings()) }
    private val storage = MemoryStorage()
    private var elapsed = 1000.seconds
    private var away = Duration.ZERO
    private var metres = 0.0
    private val clock =
        object : Clock {
            override fun now() = Replay.noon + elapsed + away
        }

    private fun holeAt(metres: Double) =
        start.moved(0.0, metres).let { Danger("at $metres", "pothole", it.latitude, it.longitude, 0) }

    private fun open(
        vararg holes: Double,
        map: MutableStateFlow<MapCopy> = MutableStateFlow(mapWith(holes.map(::holeAt))),
        storage: Storage = this.storage,
        muted: Set<String> = emptySet(),
    ) = RideKeeper(settings, map, storage, { elapsed }, clock, { muted })

    private fun RideKeeper.ride(
        kmh: Double,
        time: Duration,
    ): List<Pair<Warning, Double>> {
        val heard = mutableListOf<Pair<Warning, Double>>()
        val until = elapsed + time

        while (elapsed < until) {
            if (elapsed.inWholeMilliseconds % 1000 == 0L) {
                take(Fix(start.moved(0.0, metres), 4.0, elapsed, kmh / 3.6, direction = 0.0))
            }
            check()?.let { heard += it to metres }
            elapsed += 250.milliseconds
            metres += kmh / 3.6 / 4
        }
        return heard
    }

    @Test
    fun riding_off_starts_the_warnings_by_itself() {
        val keeper = open(400.0)
        assertNull(keeper.now.value)
        assertEquals(listOf("at 400.0"), keeper.ride(40.0, 60.seconds).flatMap { it.first.dangers })
        assertEquals(RideState.Warning, assertNotNull(keeper.now.value).moment.state)
    }

    @Test
    fun walking_and_a_short_push_do_not_start_a_ride() {
        val keeper = open()
        keeper.ride(5.0, 60.seconds)
        keeper.ride(15.0, 3.seconds)
        keeper.ride(5.0, 10.seconds)
        assertNull(keeper.now.value)
    }

    @Test
    fun a_long_red_light_does_not_end_the_ride_and_parking_does() {
        val keeper = open()
        keeper.ride(40.0, 20.seconds)
        val started = assertNotNull(keeper.now.value).startedAt
        keeper.ride(0.0, 15.minutes)
        assertEquals(started, keeper.now.value?.startedAt)
        keeper.ride(40.0, 10.seconds)
        keeper.ride(0.0, 21.minutes)
        assertNull(keeper.now.value)
        assertNull(storage.read("ride"))
    }

    @Test
    fun a_ride_without_any_position_ends_in_time() {
        val keeper = open()
        keeper.start()
        elapsed += 19.minutes
        keeper.check()
        assertTrue(assertNotNull(keeper.now.value).moment.state == RideState.Paused)
        elapsed += 1.minutes
        keeper.check()
        assertNull(keeper.now.value)
    }

    @Test
    fun a_changed_setting_waits_until_the_ride_ends() {
        val keeper = open(600.0, 1200.0, 2000.0)
        keeper.ride(40.0, 10.seconds)
        settings.value = builtInSettings(mapOf("warning.slower_metres" to "300"))
        val during = keeper.ride(40.0, 90.seconds)
        assertEquals(listOf(true, true), during.zip(listOf(600.0, 1200.0)).map { (said, at) -> at - said.second < 130 })
        keeper.stop()
        val after = keeper.ride(40.0, 60.seconds).first()
        assertTrue(2000.0 - after.second > 290)
    }

    @Test
    fun the_emergency_stop_works_during_the_ride() {
        val map = MutableStateFlow(mapWith(listOf(holeAt(400.0), holeAt(900.0))))
        val keeper = open(map = map)
        assertEquals(1, keeper.ride(40.0, 40.seconds).size)
        val saved = map.value.saved
        map.value = MapCopy(saved.copy(types = saved.types.map { it.copy(on = false) }), map.value.cells)
        assertEquals(0, keeper.ride(40.0, 60.seconds).size)
    }

    @Test
    fun a_ride_goes_on_with_its_settings_after_the_phone_closed_the_app() {
        open().ride(40.0, 20.seconds)
        settings.value = builtInSettings(mapOf("warning.slower_metres" to "300"))
        away = 5.minutes

        val again = open(700.0)
        assertNotNull(again.now.value)
        val (_, at) = again.ride(40.0, 60.seconds).single()
        assertTrue(700 - at < 130)
    }

    @Test
    fun an_old_ride_is_not_continued() {
        listOf(1.hours, (-1).hours).forEach {
            away = Duration.ZERO
            open().start()
            away = it
            assertNull(open().now.value)
            assertNull(storage.read("ride"))
        }
    }

    @Test
    fun a_full_phone_still_warns() {
        val full =
            object : Storage {
                override fun read(name: String): String? = null

                override fun write(
                    name: String,
                    value: String?,
                ) {
                    if (value != null) throw IOException("no space left")
                }
            }
        assertEquals(1, open(400.0, storage = full).ride(40.0, 60.seconds).size)
    }

    @Test
    fun starting_twice_is_one_ride_and_unreal_places_are_ignored() {
        val keeper = open()
        keeper.start()
        val first = keeper.now.value
        elapsed += 1.minutes
        keeper.start()
        keeper.take(Fix(Place(Double.NaN, 0.0), 4.0, elapsed))
        assertEquals(first, keeper.now.value)
        assertNull(keeper.lastPlace)
        keeper.take(Fix(start, 4.0, elapsed))
        assertEquals(start, keeper.lastPlace)
    }

    @Test
    fun warnings_are_sent_while_the_app_runs() =
        runTest {
            val keeper = open(300.0)
            val heard = mutableListOf<Warning>()
            backgroundScope.launch { keeper.warnings.collect { heard += it } }
            backgroundScope.launch { keeper.run() }
            runCurrent()
            assertNull(keeper.check())

            repeat(30) {
                keeper.take(Fix(start.moved(0.0, metres), 4.0, elapsed, 40 / 3.6, direction = 0.0))
                repeat(4) {
                    elapsed += 250.milliseconds
                    advanceTimeBy(250)
                    runCurrent()
                }
                metres += 40 / 3.6
            }
            assertEquals(listOf("pothole"), heard.map { it.type })
        }
}
