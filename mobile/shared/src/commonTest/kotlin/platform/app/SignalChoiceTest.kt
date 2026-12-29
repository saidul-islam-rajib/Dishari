package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsOff
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isToggleable
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import platform.app.settings.Preferences
import platform.app.settings.SavedPreferences
import platform.app.signals.SignalWay
import platform.app.signals.VibrationLevel
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import kotlin.test.Test
import kotlin.test.assertEquals

@OptIn(ExperimentalTestApi::class)
class SignalChoiceTest : ScreenTest() {
    private val types =
        """[{"key":"pothole","on":true,"canBeMuted":false,"texts":{"en":{"name":"Pothole","warning":"Pothole ahead"}}},
        {"key":"speed_breaker","on":true,"canBeMuted":true,"texts":{"en":{"name":"Speed breaker","warning":"Speed breaker ahead"}}},
        {"key":"bricks","on":false,"canBeMuted":true,"texts":{"en":{"name":"Bricks","warning":"Bricks ahead"}}},
        {"key":"nameless","on":true,"canBeMuted":true,"texts":{}}]"""
    private val index = """{"cellDegrees":0.02,"area":[],"types":"1","conditions":[],"cells":[]}"""
    private var asked = 0

    private fun createDevice(
        storage: Storage = MemoryStorage(),
        canVibrate: Boolean = true,
    ) = fakeDevice(storage, vibration = FakeVibration(canVibrate), askForNotices = { asked++ }) {
        when {
            it.url.encodedPath.endsWith("danger-types") -> json(types)
            it.url.encodedPath.endsWith("hole-map") -> json(index)
            else -> json("{}")
        }
    }

    private fun ComposeUiTest.row(name: String) = onNode(hasText(name) and isToggleable())

    private fun ComposeUiTest.press(name: String) {
        row(name).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.open(device: Device) {
        setContent { App(device) }
        waitForIdle()
        openSettings()
    }

    @Test
    fun the_voice_is_on_first_and_the_last_way_stays_on() =
        runComposeUiTest {
            val device = createDevice()
            open(device)
            row("Voice").performScrollTo().assertIsOn().assertIsNotEnabled()
            press("Vibration")
            press("Voice")
            assertEquals(setOf(SignalWay.Vibration), device.preferences.current.value.signals)
            row("Vibration").assertIsNotEnabled()
            press("Text on the screen")
            assertEquals(1, asked)
            press("Text on the screen")
            assertEquals(1, asked)
        }

    @Test
    fun a_phone_without_vibration_does_not_offer_it() =
        runComposeUiTest {
            val device = createDevice(canVibrate = false)
            device.preferences.change(Preferences(signals = setOf(SignalWay.Vibration)))
            open(device)
            row("Vibration").assertDoesNotExist()
            row("Voice").performScrollTo().assertIsOn()
        }

    @Test
    fun only_minor_dangers_have_a_switch() =
        runComposeUiTest {
            val device = createDevice()
            open(device)
            row("Pothole").assertDoesNotExist()
            row("Bricks").assertDoesNotExist()
            onNodeWithText("Always on, because they are serious: Pothole").performScrollTo().assertIsDisplayed()
            row("nameless").performScrollTo().assertIsOn()
            press("Speed breaker")
            row("Speed breaker").assertIsOff()
            assertEquals(setOf("speed_breaker"), device.preferences.current.value.muted)
            press("Speed breaker")
            assertEquals(emptySet(), device.preferences.current.value.muted)
        }

    @Test
    fun a_choice_from_an_older_app_is_kept_and_a_new_one_too() {
        val storage = MemoryStorage()
        storage.write("preferences", """{"language":"en"}""")
        assertEquals(Preferences(language = "en"), SavedPreferences(storage).current.value)
        val chosen = Preferences(signals = setOf(SignalWay.Text, SignalWay.Vibration), muted = setOf("speed_breaker"))
        SavedPreferences(storage).change(chosen)
        assertEquals(chosen, SavedPreferences(storage).current.value)
    }

    @Test
    fun a_written_warning_is_shown_large_and_leaves_by_itself() =
        runComposeUiTest {
            val device = createDevice()
            device.preferences.change(Preferences(signals = setOf(SignalWay.Text)))
            open(device)
            CoroutineScope(Dispatchers.Unconfined).launch {
                device.open().signals.tell("Pothole ahead", VibrationLevel.Serious)
            }
            waitForIdle()
            onNodeWithText("Pothole ahead").assertIsDisplayed()
            mainClock.advanceTimeBy(9000)
            waitForIdle()
            onNodeWithText("Pothole ahead").assertDoesNotExist()
        }
}
