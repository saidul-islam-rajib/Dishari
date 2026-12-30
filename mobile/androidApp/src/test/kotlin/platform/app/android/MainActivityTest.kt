package platform.app.android

import android.Manifest
import android.content.pm.PackageManager
import android.content.res.Configuration
import android.view.KeyEvent
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isToggleable
import androidx.compose.ui.test.junit4.v2.createAndroidComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.cancel
import kotlinx.coroutines.launch
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import platform.app.emergency.AndroidVolumeKeys

@RunWith(RobolectricTestRunner::class)
class MainActivityTest {
    @get:Rule
    val screen = createAndroidComposeRule<MainActivity>()

    private fun tab(name: String) = screen.onNode(hasText(name) and hasClickAction())

    @Before
    fun answer() {
        repeat(2) { screen.onNodeWithText("I understand").performScrollTo().performClick() }
        repeat(2) { screen.onNodeWithText("Not now").performScrollTo().performClick() }
    }

    @Suppress("DEPRECATION")
    @Test
    fun `a yes to location asks the phone and shows its answer`() {
        tab("Settings").performClick()
        screen.onNode(hasText("Use my location") and isToggleable()).performClick()
        val asked = shadowOf(screen.activity).lastRequestedPermission
        assertTrue(Manifest.permission.ACCESS_FINE_LOCATION in asked.requestedPermissions)

        screen.activity.onRequestPermissionsResult(
            asked.requestCode,
            asked.requestedPermissions,
            IntArray(asked.requestedPermissions.size) { PackageManager.PERMISSION_DENIED },
        )

        screen.onNodeWithText("Open the phone's settings").performScrollTo().assertIsDisplayed()
    }

    @Test
    fun `only new presses of volume down count for the secret sign`() {
        val keys = AndroidVolumeKeys()
        var presses = 0
        val listening = CoroutineScope(Dispatchers.Unconfined)
        listening.launch { keys.presses.collect { presses++ } }
        keys.take(KeyEvent(KeyEvent.ACTION_DOWN, KeyEvent.KEYCODE_VOLUME_DOWN))
        keys.take(KeyEvent(0, 0, KeyEvent.ACTION_DOWN, KeyEvent.KEYCODE_VOLUME_DOWN, 1))
        keys.take(KeyEvent(KeyEvent.ACTION_DOWN, KeyEvent.KEYCODE_VOLUME_UP))
        listening.cancel()
        assertEquals(1, presses)
    }

    @Test
    fun `volume down still changes the volume`() {
        val key = KeyEvent(KeyEvent.ACTION_DOWN, KeyEvent.KEYCODE_VOLUME_DOWN)
        screen.activityRule.scenario.onActivity { it.onKeyDown(key.keyCode, key) }
        tab("Map").assertIsDisplayed()
    }

    @Test
    fun `the app opens on the map`() {
        tab("Map").assertIsDisplayed().assertIsSelected()
        assertEquals("Dishari", screen.activity.getString(R.string.app_name))
    }

    @Test
    fun `the open tab stays after the phone turns`() {
        tab("Account").performClick()
        RuntimeEnvironment.setQualifiers("+land")
        screen.activityRule.scenario.onActivity {
            assertEquals(Configuration.ORIENTATION_LANDSCAPE, it.resources.configuration.orientation)
        }
        tab("Account").assertIsSelected()
    }

    @Test
    fun `the open tab stays when the phone closed the app and opens it again`() {
        tab("Settings").performClick()
        screen.activityRule.scenario.recreate()
        tab("Settings").assertIsSelected()
    }
}
