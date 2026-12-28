package platform.app.android

import android.content.res.Configuration
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createAndroidComposeRule
import androidx.compose.ui.test.performClick
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment

@RunWith(RobolectricTestRunner::class)
class MainActivityTest {
    @get:Rule
    val screen = createAndroidComposeRule<MainActivity>()

    private fun tab(name: String) = screen.onNode(hasText(name) and hasClickAction())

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
