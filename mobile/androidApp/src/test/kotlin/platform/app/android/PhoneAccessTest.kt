package platform.app.android

import android.Manifest
import android.content.pm.PackageManager
import android.provider.Settings
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import platform.app.location.Access
import platform.app.location.AndroidLocationAccess
import java.io.File

@RunWith(RobolectricTestRunner::class)
class PhoneAccessTest {
    private val app = RuntimeEnvironment.getApplication()

    @Test
    fun `the app and its libraries ask only for the agreed access`() {
        val asked =
            app.packageManager
                .getPackageInfo(app.packageName, PackageManager.GET_PERMISSIONS)
                .requestedPermissions
                .orEmpty()
                .filterNot { it.startsWith(app.packageName) }
        val access = JSONObject(File("../../config/phone-access.json").readText())
        val agreed =
            listOf("android", "androidEmergencySms").map(access::getJSONArray).flatMap { list ->
                List(list.length(), list::getString)
            }

        assertEquals(agreed.toSet(), asked.toSet())
    }

    @Test
    fun `the state follows what the phone allows`() {
        val access = AndroidLocationAccess(app)
        assertEquals(Access.NotAsked, access.state.value)
        access.ask()

        shadowOf(app).grantPermissions(Manifest.permission.ACCESS_COARSE_LOCATION)
        access.refresh()
        assertEquals(Access.Rough, access.state.value)

        shadowOf(app).grantPermissions(Manifest.permission.ACCESS_FINE_LOCATION)
        access.refresh()
        assertEquals(Access.Exact, access.state.value)

        shadowOf(app).denyPermissions(
            Manifest.permission.ACCESS_FINE_LOCATION,
            Manifest.permission.ACCESS_COARSE_LOCATION,
        )
        access.refresh()
        assertEquals(Access.NotAsked, access.state.value)
    }

    @Test
    fun `the phone settings open on this app`() {
        AndroidLocationAccess(app).openPhoneSettings()
        val opened = shadowOf(app).nextStartedActivity
        assertEquals(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, opened.action)
        assertEquals(app.packageName, opened.data?.schemeSpecificPart)
    }
}
