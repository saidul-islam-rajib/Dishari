package platform.app

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.coroutines.MainScope
import platform.CoreLocation.CLLocation
import platform.CoreLocation.CLLocationCoordinate2DMake
import platform.Foundation.NSDate
import platform.app.holemap.Place
import platform.app.location.readUpTime
import platform.app.location.toFix
import platform.app.riding.IosRideBackground
import platform.app.riding.RideRun
import platform.app.riding.SelfStart
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotEquals
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.seconds

@OptIn(ExperimentalForeignApi::class)
class IosRideTest {
    private fun locate(
        speed: Double,
        course: Double,
        accuracy: Double,
    ) = CLLocation(CLLocationCoordinate2DMake(23.8, 90.4), 0.0, accuracy, 1.0, course, 5.0, speed, 1.0, NSDate())

    @Test
    fun a_position_keeps_what_the_phone_knows() {
        val fix = locate(10.0, 90.0, 4.0).toFix(100.seconds)
        assertEquals(Place(23.8, 90.4), fix.place)
        assertEquals(
            listOf(4.0, 10.0, 1.0, 90.0, 5.0),
            listOf(fix.accuracyMetres, fix.speed, fix.speedAccuracy, fix.direction, fix.directionAccuracy),
        )
        assertTrue(fix.at in 98.seconds..100.seconds)
    }

    @Test
    fun a_position_leaves_open_what_the_phone_does_not_know() {
        val fix = locate(-1.0, -1.0, -1.0).toFix(100.seconds)
        assertNull(fix.speed)
        assertNull(fix.direction)
        assertTrue(fix.accuracyMetres > 100)
        assertFalse(fix.isPretended)
    }

    @Test
    fun the_clock_goes_forward() {
        val first = readUpTime()
        assertTrue(first > 0.seconds)
        assertTrue(readUpTime() >= first)
    }

    @Test
    fun without_the_right_it_cannot_start_by_itself_and_rests_calmly() {
        val background = IosRideBackground(MemoryStorage(), RideRun(MainScope()) { error("not opened") }) {}
        background.refresh()
        assertNotEquals(SelfStart.On, background.selfStart.value)
        background.rest()
    }
}
