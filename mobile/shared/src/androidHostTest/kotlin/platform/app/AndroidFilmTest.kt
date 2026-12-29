package platform.app

import android.Manifest
import android.content.pm.PackageManager
import android.hardware.Sensor
import android.hardware.SensorManager
import android.os.Looper
import androidx.camera.video.VideoRecordEvent
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.cancel
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import org.robolectric.shadows.SensorBuilder
import org.robolectric.shadows.SensorEventBuilder
import platform.app.collecting.AndroidFilmCamera
import platform.app.collecting.AndroidMotion
import platform.app.collecting.FilmEnd
import platform.app.collecting.Motion
import platform.app.collecting.chooseQuality
import platform.app.collecting.readEnd
import kotlin.time.Duration.Companion.nanoseconds

@RunWith(RobolectricTestRunner::class)
class AndroidFilmTest {
    private val app = RuntimeEnvironment.getApplication()

    @Test
    fun `the right is known without asking again and a phone needs a camera`() =
        runBlocking {
            val camera = AndroidFilmCamera(app)
            assertFalse(camera.askRight())
            shadowOf(app).grantPermissions(Manifest.permission.CAMERA)
            assertTrue(camera.askRight())
            shadowOf(app.packageManager).setSystemFeature(PackageManager.FEATURE_CAMERA, false)
            assertFalse(camera.isPossible)
            shadowOf(app.packageManager).setSystemFeature(PackageManager.FEATURE_CAMERA, true)
            assertTrue(camera.isPossible)
        }

    @Test
    fun `a full piece is complete and a lost camera is not`() {
        assertEquals(FilmEnd.Complete, readEnd(VideoRecordEvent.Finalize.ERROR_NONE))
        assertEquals(FilmEnd.Complete, readEnd(VideoRecordEvent.Finalize.ERROR_DURATION_LIMIT_REACHED))
        assertEquals(FilmEnd.Interrupted, readEnd(VideoRecordEvent.Finalize.ERROR_SOURCE_INACTIVE))
        assertEquals(FilmEnd.Interrupted, readEnd(VideoRecordEvent.Finalize.ERROR_INSUFFICIENT_STORAGE))
    }

    @Test
    fun `the size of the video follows the setting`() {
        assertNotEquals(chooseQuality(1080).toString(), chooseQuality(2160).toString())
        assertNotEquals(chooseQuality(1080).toString(), chooseQuality(720).toString())
    }

    @Test
    fun `movement comes with the time of the phone and stops with the recording`() {
        val manager = app.getSystemService(SensorManager::class.java)
        val sensor = SensorBuilder.newBuilder().setType(Sensor.TYPE_ACCELEROMETER).build()
        val seen = mutableListOf<Motion>()
        val scope = CoroutineScope(Dispatchers.Unconfined)
        scope.launch { AndroidMotion(app).samples().collect(seen::add) }

        fun move(at: Long) {
            val event = SensorEventBuilder.newBuilder(sensor, floatArrayOf(1f, 2f, 3f)).setTimestamp(at).build()
            shadowOf(manager).sendSensorEventToListeners(event)
            shadowOf(Looper.getMainLooper()).idle()
        }

        move(1)
        shadowOf(manager).addSensor(sensor)
        scope.launch { AndroidMotion(app).samples().collect(seen::add) }
        move(5)
        scope.cancel()
        move(9)
        assertEquals(listOf(Motion(5.nanoseconds, 1.0, 2.0, 3.0)), seen)
    }
}
