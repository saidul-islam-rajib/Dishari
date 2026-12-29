package platform.app

import android.Manifest
import android.app.Application
import android.location.Location
import android.location.LocationManager
import android.os.Looper
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import platform.app.holemap.Place
import platform.app.location.AndroidLocationSource
import platform.app.location.toFix
import platform.app.riding.Fix
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.seconds

@RunWith(RobolectricTestRunner::class)
class AndroidLocationSourceTest {
    private val app: Application = RuntimeEnvironment.getApplication()
    private val manager = app.getSystemService(LocationManager::class.java)
    private val fixes = mutableListOf<Fix>()

    private fun collect() =
        CoroutineScope(Dispatchers.Unconfined).launch {
            AndroidLocationSource(app).fixes(1.seconds).collect {
                fixes +=
                    it
            }
        }

    private fun place(second: Int) =
        Location(LocationManager.GPS_PROVIDER).apply {
            latitude = 23.8
            longitude = 90.4
            accuracy = 5f
            elapsedRealtimeNanos = second * 1_000_000_000L
        }

    @Test
    fun `positions come while they are wanted and stop afterwards`() {
        shadowOf(app).grantPermissions(Manifest.permission.ACCESS_FINE_LOCATION)
        val job = collect()
        shadowOf(manager).simulateLocation(place(2))
        shadowOf(Looper.getMainLooper()).idle()
        shadowOf(manager).setProviderEnabled(LocationManager.GPS_PROVIDER, false)
        shadowOf(manager).setProviderEnabled(LocationManager.GPS_PROVIDER, true)
        shadowOf(Looper.getMainLooper()).idle()

        assertEquals(listOf(Fix(Place(23.8, 90.4), 5.0, 2.seconds)), fixes)
        job.cancel()
        assertTrue(shadowOf(manager).getLocationRequests(LocationManager.GPS_PROVIDER).isEmpty())
    }

    @Test
    fun `a phone without GPS gives no positions and no crash`() {
        shadowOf(app).grantPermissions(Manifest.permission.ACCESS_FINE_LOCATION)
        shadowOf(manager).removeProvider(LocationManager.GPS_PROVIDER)
        assertTrue(collect().isCompleted)
    }

    @Test
    fun `everything the phone knows is used and the rest is left open`() {
        val bare = Location(LocationManager.GPS_PROVIDER).toFix()
        assertNull(bare.speed)
        assertNull(bare.direction)
        assertTrue(bare.accuracyMetres > 100)
        assertFalse(bare.isPretended)
        assertTrue(place(1).apply { isMock = true }.toFix().isPretended)

        val full =
            place(1)
                .apply {
                    speed = 10f
                    speedAccuracyMetersPerSecond = 1f
                    bearing = 90f
                    bearingAccuracyDegrees = 5f
                }.toFix()
        assertEquals(
            listOf(10.0, 1.0, 90.0, 5.0),
            listOf(full.speed, full.speedAccuracy, full.direction, full.directionAccuracy),
        )
    }
}
