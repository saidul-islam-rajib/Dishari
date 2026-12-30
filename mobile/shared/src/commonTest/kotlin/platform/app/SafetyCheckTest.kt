package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.runBlocking
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.SafetyCheck
import platform.app.settings.Preferences
import platform.app.settings.SettingValues
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

@OptIn(ExperimentalTestApi::class)
class SafetyCheckTest : ScreenTest() {
    private var now = Instant.parse("2027-01-01T04:00:00Z")
    private val clock =
        object : Clock {
            override fun now() = this@SafetyCheckTest.now
        }
    private val storage = MemoryStorage()

    private fun check(settings: Map<String, String> = emptyMap()): SafetyCheck {
        val values: SettingValues = builtInSettings(settings)
        return SafetyCheck(storage, MutableStateFlow(values), clock)
    }

    private fun fix(kmh: Double?) = Fix(Place(23.79, 90.41), 6.0, 1.seconds, kmh?.div(3.6))

    private fun ComposeUiTest.open(preferences: Preferences = Preferences()): Device {
        val device = fakeDevice()
        device.preferences.change(preferences)
        setContent { App(device) }
        waitForIdle()
        return device
    }

    @Test
    fun it_comes_back_only_after_some_hours_even_when_the_app_was_closed() {
        assertTrue(check().isDue())
        check().finish()
        now += 5.hours
        assertFalse(check().isDue())
        now += 1.hours
        assertTrue(check().isDue())
    }

    @Test
    fun a_clock_that_was_set_back_or_a_broken_note_does_not_hide_it_forever() {
        check().finish()
        now -= 48.hours
        assertTrue(check().isDue())
        storage.write("safety-check", "broken")
        assertTrue(check().isDue())
    }

    @Test
    fun the_team_can_switch_it_off() = assertFalse(check(mapOf("safety.check_hours" to "0")).isDue())

    @Test
    fun only_a_real_speed_counts_as_moving() {
        val check = check()
        listOf(null to false, 1.0 to false, 40.0 to true, 0.0 to false).forEach { (kmh, isMoving) ->
            check.take(fix(kmh))
            assertEquals(isMoving, check.isMoving.value)
        }
    }

    @Test
    fun one_tap_finishes_the_list() =
        runComposeUiTest {
            open()
            onNodeWithText("Helmet on and strap closed").assertExists()
            onNodeWithText("All fine").performScrollTo().performClick()
            onNodeWithText("Before you ride").assertDoesNotExist()
        }

    @Test
    fun it_can_be_skipped() =
        runComposeUiTest {
            open()
            onNodeWithText("Skip").performScrollTo().performClick()
            onNodeWithText("Before you ride").assertDoesNotExist()
        }

    @Test
    fun it_hides_while_moving_and_when_the_rider_does_not_want_it() =
        runComposeUiTest {
            val device = open()
            val parts = runBlocking { device.open() }
            parts.safety.take(fix(20.0))
            waitForIdle()
            onNodeWithText("Before you ride").assertDoesNotExist()
            parts.safety.take(fix(0.0))
            waitForIdle()
            onNodeWithText("Before you ride").assertExists()
            device.preferences.change(Preferences(checksSafety = false))
            waitForIdle()
            onNodeWithText("Before you ride").assertDoesNotExist()
        }

    @Test
    fun the_rider_switches_it_off_in_the_settings() =
        runComposeUiTest {
            val device = open()
            onNodeWithText("Settings").performClick()
            onNodeWithText("Safety check before a ride").performScrollTo().performClick()
            assertFalse(device.preferences.current.value.checksSafety)
        }

    @Test
    fun a_ride_that_started_by_itself_counts_as_a_skipped_check() =
        runComposeUiTest {
            val parts = runBlocking { open().open() }
            parts.rides.start()
            parts.rides.stop()
            waitForIdle()
            onNodeWithText("Before you ride").assertDoesNotExist()
        }
}
