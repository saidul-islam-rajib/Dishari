package platform.app

import kotlinx.coroutines.flow.MutableStateFlow
import platform.app.holemap.Danger
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.Pass
import platform.app.riding.PassResult
import platform.app.riding.PassSpeed
import platform.app.riding.PassSpeeds
import platform.app.riding.Position
import platform.app.riding.RideCounts
import platform.app.riding.RideKeeper
import platform.app.riding.SpeedRules
import platform.app.riding.SpeedSums
import platform.app.riding.SpeedTrail
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

class PassSpeedTest : ScreenTest() {
    private val start = Place(23.8, 90.4)

    private fun SpeedTrail.ride(
        metres: IntRange,
        speed: Double,
        isSteady: Boolean = true,
    ) = metres.step(10).forEach {
        take(Position(start.moved(0.0, it.toDouble()), speed, 0.0, 3.0, isSteady, 0.seconds))
    }

    @Test
    fun the_speed_before_is_taken_well_before_the_danger() {
        val trail = SpeedTrail(SpeedRules(100.0, 20.0))
        assertNull(trail.read())
        trail.ride(0..200, 15.0)
        trail.ride(210..250, 5.0)
        val speed = trail.read()!!
        assertEquals(54.0, speed.beforeKmh, 0.01)
        assertEquals(18.0, speed.atKmh, 0.01)
    }

    @Test
    fun a_short_way_a_traffic_jam_and_a_lost_position_are_not_compared() {
        val short = SpeedTrail(SpeedRules(100.0, 20.0))
        short.ride(0..80, 15.0)
        assertNull(short.read())

        val jam = SpeedTrail(SpeedRules(100.0, 20.0))
        jam.ride(0..200, 5.0)
        assertNull(jam.read())

        val lost = SpeedTrail(SpeedRules(100.0, 20.0))
        lost.ride(0..200, 15.0)
        lost.ride(210..210, 15.0, isSteady = false)
        assertNull(lost.read())
        lost.ride(220..260, 15.0)
        assertNull(lost.read())
    }

    @Test
    fun only_passes_that_tell_something_are_added_up() {
        fun pass(
            result: PassResult,
            speed: PassSpeed? = PassSpeed(40.0, 30.04),
        ) = Pass("h", "pothole", Replay.noon, result, speed = speed)

        val sums = PassResult.entries.fold(PassSpeeds()) { sums, result -> sums + pass(result) }.rounded()
        val one = SpeedSums(1, 40.0, 10.0, 99.2)
        assertEquals(PassSpeeds(one, one, SpeedSums(2, 80.0, 19.9, 198.4)), sums)
        assertEquals(PassSpeeds(), PassSpeeds() + pass(PassResult.Warned, null))
    }

    @Test
    fun a_ride_reports_how_much_the_rider_slowed_down() {
        var elapsed = Duration.ZERO
        val clock =
            object : Clock {
                override fun now() = Replay.noon + elapsed
            }
        val dangers =
            listOf("pothole" to 600.0, "speed_breaker" to 1200.0).map { (type, metres) ->
                start.moved(0.0, metres).moved(90.0, 3.0).let { Danger(type, type, it.latitude, it.longitude, 0) }
            }
        lateinit var counts: RideCounts
        val passes = mutableListOf<Pass>()
        val keeper =
            RideKeeper(
                MutableStateFlow(builtInSettings()),
                MutableStateFlow(mapWith(dangers)),
                MemoryStorage(),
                { elapsed },
                clock,
                { setOf("speed_breaker") },
                onEnd = { counts = it },
                onPass = passes::addAll,
            )
        keeper.start()
        var metres = 0.0

        while (metres < 1205.0) {
            val speed = if (metres in 500.0..650.0) 5.0 else 12.0
            if (elapsed.inWholeMilliseconds % 1000 == 0L) {
                val place = start.moved(0.0, metres).moved(90.0, 3.0)
                keeper.take(Fix(place, 0.5, elapsed, speed, 0.5, 0.0, 1.0))
            }
            keeper.check()
            elapsed += 250.milliseconds
            metres += speed / 4
        }
        keeper.stop()

        assertEquals(listOf(PassResult.Warned, PassResult.Muted), passes.map { it.result })
        val (warned, late, silent) = counts.speeds
        assertEquals(1, warned.passes)
        assertTrue(warned.drop > 20, "$warned")
        assertEquals(0, late.passes)
        assertEquals(1, silent.passes)
        assertTrue(silent.drop < 3, "$silent")
    }

    @Test
    fun a_phone_is_named_once_with_its_maker() {
        assertEquals("Invented One", nameModel("Invented", "One"))
        assertEquals("invented One", nameModel("Invented", "invented One"))
        assertEquals("One", nameModel(null, " One "))
        assertNull(nameModel("Invented", " "))
        assertNull(nameModel(null, null))
        assertEquals(64, nameModel("Invented", "x".repeat(90))!!.length)
    }
}
