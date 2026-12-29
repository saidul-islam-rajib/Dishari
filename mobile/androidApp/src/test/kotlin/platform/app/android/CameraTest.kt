package platform.app.android

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.content.pm.PackageManager
import android.provider.MediaStore
import androidx.activity.ComponentActivity
import androidx.core.content.FileProvider
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.async
import kotlinx.io.files.Path
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import platform.app.reporting.AndroidCamera
import platform.app.reporting.ShotKind
import platform.app.reporting.ShotResult
import java.io.File
import kotlin.time.Duration.Companion.seconds

@OptIn(ExperimentalCoroutinesApi::class)
@Suppress("DEPRECATION")
@RunWith(RobolectricTestRunner::class)
class CameraTest {
    private val app = RuntimeEnvironment.getApplication()
    private val camera = AndroidCamera(app)
    private val controller = Robolectric.buildActivity(ComponentActivity::class.java).create()
    private val activity = controller.get()

    @Before
    fun open() {
        val known = FileProvider::class.java.getDeclaredField("sCache").apply { isAccessible = true }
        (known.get(null) as MutableMap<*, *>).clear()
        camera.attach(activity)
        controller.start().resume()
    }

    private fun take(kind: ShotKind) =
        CoroutineScope(Dispatchers.Unconfined).async {
            camera.take(kind, Path(File(app.filesDir, "reports/shot").path), 10.seconds)
        }

    private fun allow() = shadowOf(app).grantPermissions(Manifest.permission.CAMERA)

    private fun answer(code: Int): Intent {
        val asked = shadowOf(activity).nextStartedActivityForResult
        shadowOf(activity).receiveResult(asked.intent, code, null)
        return asked.intent
    }

    @Test
    fun `a picture goes to the private folder of the app`() {
        allow()
        val shot = take(ShotKind.Picture)
        val asked = answer(Activity.RESULT_OK)

        assertEquals(MediaStore.ACTION_IMAGE_CAPTURE, asked.action)
        assertEquals(
            "content://${app.packageName}.files/reports/shot",
            asked.extras?.get(MediaStore.EXTRA_OUTPUT).toString(),
        )
        assertEquals(ShotResult.Taken, shot.getCompleted())
    }

    @Test
    fun `a video is asked to be short, and can be cancelled`() {
        allow()
        val shot = take(ShotKind.Video)
        val asked = answer(Activity.RESULT_CANCELED)

        assertEquals(10, asked.getIntExtra(MediaStore.EXTRA_DURATION_LIMIT, 0))
        assertEquals(ShotResult.Cancelled, shot.getCompleted())
    }

    @Test
    fun `without the right the camera stays closed`() {
        val shot = take(ShotKind.Picture)
        val asked = shadowOf(activity).lastRequestedPermission
        assertEquals(listOf(Manifest.permission.CAMERA), asked.requestedPermissions.toList())
        activity.onRequestPermissionsResult(
            asked.requestCode,
            asked.requestedPermissions,
            intArrayOf(PackageManager.PERMISSION_DENIED),
        )
        assertEquals(ShotResult.NotAllowed, shot.getCompleted())
    }

    @Test
    fun `a phone without a camera or without a camera app says so`() {
        shadowOf(app.packageManager).setSystemFeature(PackageManager.FEATURE_CAMERA_ANY, false)
        assertTrue(camera.kinds.isEmpty())
        shadowOf(app.packageManager).setSystemFeature(PackageManager.FEATURE_CAMERA_ANY, true)
        assertEquals(ShotKind.entries.toSet(), camera.kinds)

        allow()
        shadowOf(app).checkActivities(true)
        assertEquals(ShotResult.NotPossible, take(ShotKind.Picture).getCompleted())
        val lonely =
            CoroutineScope(Dispatchers.Unconfined).async {
                AndroidCamera(app).take(ShotKind.Picture, Path("shot"), 10.seconds)
            }
        assertEquals(ShotResult.NotPossible, lonely.getCompleted())
    }
}
