package platform.app

import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import platform.app.collecting.Motion
import platform.app.emergency.CrashFinder
import platform.app.emergency.CrashRules
import platform.app.emergency.CrashWatch
import platform.app.holemap.Place
import platform.app.riding.Fix
import kotlin.random.Random
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

private val BEGIN = 100.seconds

@OptIn(ExperimentalCoroutinesApi::class)
class CrashTest : ScreenTest() {
    private val rules = CrashRules.from(builtInSettings())

    private fun crashRoad(
        at: Duration = 20.seconds,
        strength: Double = 60.0,
        roughness: Double = 0.4,
    ) = DrawnRoad(roughness = roughness).shake(at..at + 80.milliseconds, strength)

    private fun fixes(
        until: Duration,
        lost: ClosedRange<Duration>? = null,
        isPretended: Boolean = false,
        kmhAt: (Double) -> Double,
    ) = (0..(until / 1.seconds).toInt())
        .map { it.seconds }
        .filterNot { lost != null && it in lost }
        .map { Fix(Place(23.8, 90.4), 4.0, BEGIN + it, kmhAt(it / 1.seconds) / 3.6, isPretended = isPretended) }

    private fun find(
        motions: List<Motion>,
        fixes: List<Fix>,
        finder: CrashFinder = CrashFinder(rules),
    ): List<Pair<Duration, Duration>> =
        (fixes.map { it.at to it } + motions.map { it.at to it }).sortedBy { it.first }.mapNotNull { (at, event) ->
            val crash = if (event is Fix) finder.take(event) else finder.take(event as Motion)
            crash?.let { it - BEGIN to at - BEGIN }
        }

    private fun stopAt(
        second: Double,
        kmh: Double = 40.0,
        within: Double = 1.0,
    ) = { now: Double -> (kmh * (1 - (now - second) / within)).coerceIn(0.0, kmh) }

    @Test
    fun a_hit_a_fast_stop_and_no_movement_is_a_crash() {
        listOf(20.0, 40.0, 60.0).forEach { kmh ->
            val (at, foundAt) =
                find(
                    crashRoad().samples(45.seconds),
                    fixes(45.seconds, kmhAt = stopAt(20.0, kmh)),
                ).single()
            assertTrue(at in 20.seconds..20.1.seconds, "$kmh")
            assertTrue(foundAt in 30.seconds..33.seconds, "$kmh found after $foundAt")
        }
    }

    @Test
    fun a_rider_who_slides_and_tumbles_is_found_once() {
        val road = crashRoad().shake(20.6.seconds..20.7.seconds, 45.0).shake(22.seconds..22.1.seconds, 35.0)
        assertEquals(1, find(road.samples(60.seconds), fixes(60.seconds, kmhAt = stopAt(20.0, within = 3.0))).size)
    }

    @Test
    fun a_crash_shortly_after_a_hard_hole_is_found() {
        val road = DrawnRoad().hole(17.seconds, 45.0).shake(20.seconds..20.1.seconds, 60.0)
        val found = find(road.samples(45.seconds), fixes(45.seconds, kmhAt = stopAt(20.0)))
        assertTrue(found.single().first >= 20.seconds)
    }

    @Test
    fun a_hard_hole_with_the_ride_going_on_is_no_crash() {
        val road = DrawnRoad().hole(20.seconds, 60.0)
        assertTrue(find(road.samples(60.seconds), fixes(60.seconds) { 40.0 }).isEmpty())
        assertTrue(find(road.samples(60.seconds), fixes(60.seconds, kmhAt = stopAt(20.0, within = 12.0))).isEmpty())
    }

    @Test
    fun a_rider_who_rides_on_soon_is_not_asked() {
        val stopped = stopAt(20.0)
        val ridesOn = fixes(60.seconds) { if (it < 27) stopped(it) else 20.0 }
        assertTrue(find(crashRoad().samples(60.seconds), ridesOn).isEmpty())
    }

    @Test
    fun a_hard_stop_at_a_light_is_no_crash() {
        val road = DrawnRoad().brake(20.seconds..22.seconds, -8.0)
        assertTrue(find(road.samples(60.seconds), fixes(60.seconds, kmhAt = stopAt(20.0, within = 2.0))).isEmpty())
    }

    @Test
    fun a_dropped_phone_is_no_crash() {
        val road = DrawnRoad().drop(20.seconds)
        assertTrue(find(road.samples(60.seconds), fixes(60.seconds) { 40.0 }).isEmpty())
        assertTrue(find(road.samples(60.seconds), fixes(60.seconds) { 0.0 }).isEmpty())
        assertTrue(find(road.samples(60.seconds), fixes(60.seconds, kmhAt = stopAt(20.0, kmh = 6.0))).isEmpty())
    }

    @Test
    fun in_a_tunnel_only_a_phone_that_lies_still_is_asked() {
        val lost = 19.seconds..90.seconds
        val riding = DrawnRoad(roughness = 1.5).hole(20.seconds, 60.0).samples(90.seconds)
        assertTrue(find(riding, fixes(90.seconds, lost) { 40.0 }).isEmpty())

        val lying =
            DrawnRoad(roughness = 1.5).samples(20.seconds) +
                DrawnRoad(BEGIN + 20.seconds, roughness = 0.05)
                    .shake(0.1.seconds..0.2.seconds, 60.0)
                    .samples(40.seconds)
        assertEquals(1, find(lying, fixes(90.seconds, lost) { 40.0 }).size)
    }

    @Test
    fun old_unknown_and_pretended_speeds_prove_nothing() {
        val motions = crashRoad().samples(60.seconds)
        assertTrue(find(motions, emptyList()).isEmpty())
        assertTrue(find(motions, fixes(60.seconds, isPretended = true, kmhAt = stopAt(20.0))).isEmpty())
        assertTrue(find(motions, fixes(60.seconds, 10.seconds..60.seconds) { 40.0 }).isEmpty())
        assertTrue(find(motions, fixes(60.seconds, kmhAt = stopAt(20.0)).map { it.copy(speed = null) }).isEmpty())
    }

    @Test
    fun hundred_bumpy_kilometres_start_nothing() {
        val random = Random(11)
        val finder = CrashFinder(rules)
        val found =
            (0 until 15).flatMap { part ->
                val from = BEGIN + 10.minutes * part
                val road = DrawnRoad(from, roughness = 2.0, seed = part)
                repeat(40) { road.hole((random.nextDouble() * 590).seconds, 10 + random.nextDouble() * 60) }
                repeat(10) { road.breaker((random.nextDouble() * 590).seconds, 15.0) }
                val fixes =
                    (0 until 600).map { second ->
                        val kmh = if (second % 120 in 90..110) maxOf(0.0, 40.0 - (second % 120 - 90) * 6) else 40.0
                        Fix(Place(23.8, 90.4), 5.0, from + second.seconds, kmh / 3.6)
                    }
                find(road.samples(599.seconds), fixes, finder)
            }
        assertTrue(found.isEmpty(), "$found")
    }

    @Test
    fun the_watch_listens_only_during_a_ride_and_only_when_it_is_on() =
        runTest {
            val motions = MutableSharedFlow<Motion>(extraBufferCapacity = 10_000)
            val settings = MutableStateFlow(builtInSettings())
            val isRiding = MutableStateFlow(false)
            val watch = CrashWatch({ motions }, settings)
            backgroundScope.launch { watch.run(isRiding) }
            runCurrent()
            assertEquals(0, motions.subscriptionCount.value)

            isRiding.value = true
            runCurrent()
            assertEquals(1, motions.subscriptionCount.value)
            crashAll(watch, motions) { runCurrent() }
            assertNotNull(watch.crash.value)
            watch.clear()
            assertNull(watch.crash.value)

            settings.value = builtInSettings(mapOf("crash.is_watched" to "false"))
            runCurrent()
            assertEquals(0, motions.subscriptionCount.value)
            crashAll(watch, motions) { runCurrent() }
            assertNull(watch.crash.value)
        }

    private fun crashAll(
        watch: CrashWatch,
        motions: MutableSharedFlow<Motion>,
        settle: () -> Unit,
    ) {
        val events =
            fixes(45.seconds, kmhAt = stopAt(20.0)).map { it.at to it } +
                crashRoad().samples(45.seconds).map { it.at to it }
        events.sortedBy { it.first }.forEach { (_, event) ->
            if (event is Fix) watch.take(event) else motions.tryEmit(event as Motion)
            settle()
        }
    }
}
