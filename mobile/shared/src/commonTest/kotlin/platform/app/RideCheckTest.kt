package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.runTest
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.LOCATION
import platform.app.holemap.Place
import platform.app.location.Access
import platform.app.riding.CalmPhone
import platform.app.riding.Fix
import platform.app.riding.PhoneState
import platform.app.riding.Trouble
import platform.app.riding.checkRide
import platform.app.settings.Preferences
import platform.app.signals.SignalWay
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.seconds

private class FakePhone(
    var troubles: Set<Trouble> = emptySet(),
    var listener: String? = null,
) : PhoneState {
    val opened = mutableListOf<Trouble>()

    override fun findTroubles() = troubles

    override fun nameListener() = listener

    override fun readBattery(): Int? = null

    override fun openSettings(trouble: Trouble) {
        opened += trouble
    }
}

@OptIn(ExperimentalTestApi::class)
class RideCheckTest : ScreenTest() {
    private val phone = FakePhone()
    private val voice = FakeVoice()
    private val location = FakeLocation(Access.Exact)
    private val storage = MemoryStorage()
    private val index =
        """{"cellDegrees":0.02,"area":[{"latitude":23,"longitude":90},{"latitude":24,"longitude":90},
        {"latitude":24,"longitude":91},{"latitude":23,"longitude":91}],"types":"1","conditions":[],"cells":[]}"""
    private val types = """[{"key":"pothole","on":true,"canBeMuted":false,"texts":{}}]"""

    private fun createDevice(hasMap: Boolean = true) =
        fakeDevice(storage, location = location, voice = voice, phone = phone) {
            when {
                it.url.encodedPath.endsWith("danger-types") && hasMap -> json(types)
                it.url.encodedPath.endsWith("hole-map") && hasMap -> json(index)
                else -> json("{}")
            }
        }.also { it.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), true, "en") }

    private suspend fun Device.findTroubles() = checkRide(open()).troubles

    private fun ComposeUiTest.press(name: String) {
        onNodeWithText(name).performScrollTo().performClick()
        waitForIdle()
    }

    @Test
    fun a_phone_that_is_ready_has_no_troubles() =
        runTest {
            val device = createDevice()
            device.open().holeMap.refresh()
            val check = device.checkRide(device.open())
            assertTrue(check.canWarn)
            assertEquals(emptyList(), check.troubles)
            assertNull(check.listener)
        }

    @Test
    fun each_reason_for_no_location_has_its_own_name() =
        runTest {
            val device = createDevice()
            device.open().holeMap.refresh()
            location.state.value = Access.Rough
            assertEquals(listOf(Trouble.RoughLocation), device.findTroubles())
            location.state.value = Access.Refused
            assertEquals(listOf(Trouble.NoLocationRight), device.findTroubles())
            device.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), false, "en")
            assertEquals(listOf(Trouble.NoAgreement), device.findTroubles())
            assertFalse(device.checkRide(device.open()).canWarn)
        }

    @Test
    fun without_saved_holes_or_outside_the_area_it_says_so() =
        runTest {
            val device = createDevice()
            assertEquals(listOf(Trouble.NoMap), device.findTroubles())
            val parts = device.open()
            parts.holeMap.refresh()
            parts.rides.take(Fix(Place(10.0, 90.5), 4.0, 1.seconds))
            assertEquals(listOf(Trouble.OutsideArea), device.findTroubles())
            parts.rides.take(Fix(Place(23.5, 90.5), 4.0, 2.seconds))
            assertEquals(emptyList(), device.findTroubles())
        }

    @Test
    fun only_troubles_of_the_chosen_signals_count() =
        runTest {
            val device = createDevice()
            device.open().holeMap.refresh()
            phone.troubles = setOf(Trouble.NoNotices, Trouble.SoundOff, Trouble.BatterySaving)
            phone.listener = "Helmet"
            assertEquals(listOf(Trouble.BatterySaving, Trouble.SoundOff), device.findTroubles())
            assertEquals("Helmet", device.checkRide(device.open()).listener)
            device.preferences.change(Preferences(signals = setOf(SignalWay.Text)))
            assertEquals(listOf(Trouble.BatterySaving, Trouble.NoNotices), device.findTroubles())
            assertNull(device.checkRide(device.open()).listener)
        }

    @Test
    fun a_missing_voice_is_known_once_the_voice_was_asked() =
        runTest {
            voice.canSpeak = false
            val device = createDevice()
            val parts = device.open()
            parts.holeMap.refresh()
            assertEquals(emptyList(), device.findTroubles())
            CoroutineScope(Dispatchers.Unconfined).launch { parts.signals.keepReady() }
            assertEquals(listOf(Trouble.NoVoice), device.findTroubles())
        }

    @Test
    fun a_ride_that_the_phone_stopped_is_told_until_it_is_read() =
        runTest {
            createDevice().open().rides.start()
            val device = createDevice()
            val parts = device.open()
            parts.holeMap.refresh()
            parts.rides.stop()
            assertEquals(listOf(Trouble.StoppedBefore), device.findTroubles())
            assertEquals(listOf(Trouble.StoppedBefore), createDevice().findTroubles() - Trouble.NoMap)
            parts.rides.forgetStop()
            assertEquals(emptyList(), device.findTroubles())
        }

    @Test
    fun the_rider_sees_the_trouble_and_opens_the_right_settings() =
        runComposeUiTest {
            phone.troubles = setOf(Trouble.LocationOff)
            phone.listener = "Helmet"
            val device = createDevice()
            setContent { App(device) }
            waitForIdle()
            onNodeWithText("The app can't warn you yet.").assertIsDisplayed()
            onNodeWithText("The sound comes from Helmet.").assertExists()
            press("Switch location on")
            assertEquals(listOf(Trouble.LocationOff), phone.opened)
            phone.troubles = emptySet()
            mainClock.advanceTimeBy(3500)
            waitForIdle()
            onNodeWithText("Ready. Warnings start when you ride.").performScrollTo().assertIsDisplayed()
        }

    @Test
    fun each_location_trouble_is_fixed_in_its_own_place() =
        runComposeUiTest {
            val device = createDevice()
            device.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), false, "en")
            location.state.value = Access.NotAsked
            setContent { App(device) }
            waitForIdle()
            press("Use my location")
            assertEquals(1, location.asked)
            location.state.value = Access.NotAsked
            mainClock.advanceTimeBy(3500)
            press("Allow location")
            assertEquals(2, location.asked)
        }

    @Test
    fun one_press_plays_a_test_warning() =
        runComposeUiTest {
            val device = createDevice()
            setContent { App(device) }
            waitForIdle()
            press("Test the warning")
            assertTrue("This is a test. Pothole ahead." in voice.heard)
        }

    @Test
    fun during_a_ride_it_shows_only_the_ride_and_a_way_to_end_it() =
        runComposeUiTest {
            phone.troubles = setOf(Trouble.BatterySaving)
            val device = createDevice()
            setContent { App(device) }
            waitForIdle()
            CoroutineScope(Dispatchers.Unconfined).launch { device.open().rides.start() }
            waitForIdle()
            onNodeWithText("Test the warning").assertDoesNotExist()
            onNodeWithText("Open battery settings").assertDoesNotExist()
            onNodeWithText("End ride").performClick()
            waitForIdle()
            onNodeWithText("Test the warning").assertExists()
        }

    @Test
    fun a_calm_phone_has_nothing_to_say() {
        assertEquals(emptySet(), CalmPhone.findTroubles())
        assertNull(CalmPhone.nameListener())
        assertNull(CalmPhone.readBattery())
        CalmPhone.openSettings(Trouble.SoundOff)
    }
}
