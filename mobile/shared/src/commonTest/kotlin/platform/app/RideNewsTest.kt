package platform.app

import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import platform.app.holemap.Coverage
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.NewsRules
import platform.app.riding.Position
import platform.app.riding.RideKeeper
import platform.app.riding.RideMoment
import platform.app.riding.RideNews
import platform.app.riding.RideState
import platform.app.riding.RideTeller
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

class RideNewsTest : ScreenTest() {
    private val teller = RideTeller(NewsRules(5.seconds, 3.seconds))
    private var at = 0.seconds

    private fun stay(
        state: RideState,
        time: Duration,
    ): List<RideNews> =
        buildList {
            val until = at + time
            while (at < until) {
                teller.take(state, at, false)?.let(::add)
                at += 250.milliseconds
            }
        }

    @Test
    fun a_long_tunnel_gives_one_signal_in_and_one_out() {
        assertEquals(emptyList(), stay(RideState.Warning, 60.seconds))
        assertEquals(listOf(RideNews.Paused), stay(RideState.Paused, 300.seconds))
        assertEquals(listOf(RideNews.Back), stay(RideState.Warning, 60.seconds))
    }

    @Test
    fun a_short_bridge_and_a_position_that_comes_and_goes_stay_silent() {
        assertEquals(emptyList(), stay(RideState.Paused, 4.seconds) + stay(RideState.Warning, 10.seconds))
        assertEquals(listOf(RideNews.Paused), stay(RideState.Paused, 10.seconds))
        val restless = List(10) { stay(RideState.Warning, 2.seconds) + stay(RideState.Paused, 2.seconds) }
        assertEquals(emptyList(), restless.flatten())
    }

    @Test
    fun a_place_without_a_map_is_told_once_also_when_the_position_is_lost_there() {
        assertEquals(listOf(RideNews.NoMap), stay(RideState.NoMap, 20.seconds))
        assertEquals(emptyList(), stay(RideState.Paused, 20.seconds) + stay(RideState.NoMap, 20.seconds))
        assertEquals(listOf(RideNews.Back), stay(RideState.Warning, 20.seconds))
    }

    @Test
    fun coming_out_of_a_tunnel_without_a_map_is_told() {
        stay(RideState.Paused, 20.seconds)
        assertEquals(listOf(RideNews.NoMap), stay(RideState.NoMap, 20.seconds))
    }

    @Test
    fun a_warning_already_says_that_warnings_are_back() {
        stay(RideState.Paused, 20.seconds)
        assertNull(teller.take(RideState.Warning, at, true))
        assertEquals(emptyList(), stay(RideState.Warning, 20.seconds))
    }

    @Test
    fun the_state_follows_the_position_and_the_map() {
        val steady = Position(Place(23.8, 90.4), 10.0, 0.0, 4.0, true, 1.seconds)
        assertEquals(RideState.Paused, RideMoment(null).state)
        assertEquals(RideState.Paused, RideMoment(steady.copy(isSteady = false)).state)
        assertEquals(RideState.Warning, RideMoment(steady).state)
        assertEquals(RideState.NoMap, RideMoment(steady, coverage = Coverage.NotSaved).state)
        assertEquals(RideState.NoMap, RideMoment(steady, coverage = Coverage.OutsideArea).state)
    }

    @OptIn(ExperimentalCoroutinesApi::class)
    @Test
    fun a_ride_tells_when_the_position_stops_and_returns() =
        runTest {
            val start = Place(23.8, 90.4)
            var now = 1000.seconds
            var metres = 0.0
            val map = MutableStateFlow(mapWith(emptyList()))
            val keeper = RideKeeper(MutableStateFlow(builtInSettings()), map, MemoryStorage(), { now })
            val heard = mutableListOf<RideNews>()
            backgroundScope.launch { keeper.news.collect { heard += it } }
            runCurrent()

            fun ride(
                seconds: Int,
                hasPosition: Boolean,
            ) = repeat(seconds) {
                now += 1.seconds
                metres += 10
                if (hasPosition) keeper.take(Fix(start.moved(0.0, metres), 4.0, now, 10.0, direction = 0.0))
                keeper.check()
            }

            ride(30, true)
            ride(60, false)
            ride(30, true)
            runCurrent()
            assertEquals(listOf(RideNews.Paused, RideNews.Back), heard)

            map.value = MapCopy()
            ride(30, true)
            runCurrent()
            assertEquals(RideNews.NoMap, heard.last())
            assertEquals(3, heard.size)
        }
}
