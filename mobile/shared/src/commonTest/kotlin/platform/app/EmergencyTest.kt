package platform.app

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.platform.UriHandler
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.connection.ServerRefusal
import platform.app.emergency.NumberBook
import platform.app.emergency.cleanNumber
import platform.app.emergency.emergencyNumber
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

private const val INVENTED = "01000000001"

@OptIn(ExperimentalTestApi::class)
class EmergencyTest : ScreenTest() {
    private val dialled = mutableListOf<String>()
    private var canDial = true
    private var elapsed = 100.seconds

    private val dialler =
        object : UriHandler {
            override fun openUri(uri: String) {
                dialled += uri
                require(canDial)
            }
        }

    private fun offline(isNew: Boolean = false): Device {
        val storage = MemoryStorage()
        storage.write("settings", """{ "values": { "emergency.number": "$INVENTED" } }""")
        return fakeDevice(storage, isNew = isNew, elapsed = { elapsed }) { throw IOException("no internet") }
    }

    private fun ComposeUiTest.open(device: Device) {
        setContent { CompositionLocalProvider(LocalUriHandler provides dialler) { App(device) } }
        waitForIdle()
    }

    private fun ComposeUiTest.press(name: String) {
        onNode(hasText(name) and hasClickAction()).performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.ride(
        device: Device,
        speed: Double,
    ) {
        CoroutineScope(Dispatchers.Unconfined).launch {
            val rides = device.open().rides
            rides.start()
            repeat(6) {
                elapsed += 1.seconds
                rides.take(Fix(Place(23.75 + it * speed / 111_000, 90.38), 4.0, elapsed, speed, direction = 0.0))
            }
            rides.check()
        }
        waitForIdle()
    }

    private fun office(
        name: String = "Invented hospital",
        hours: String = "null",
    ) = """[{"id":"1","kind":"Hospital","office":"$name","number":"01000000002","hours":$hours,""" +
        """"checkedAt":"2027-01-01T00:00:00Z"}]"""

    private fun book(
        storage: Storage = MemoryStorage(),
        answer: Answer,
    ) = NumberBook(storage, fakeServer(answer = answer), MutableStateFlow(builtInSettings()), 1)

    @Test
    fun two_taps_open_the_dialler_without_internet_or_account() =
        runComposeUiTest {
            open(offline())
            press("SOS")
            press("Call $INVENTED")

            assertEquals(listOf("tel:$INVENTED"), dialled)
        }

    @Test
    fun two_taps_are_enough_at_the_first_start_too() =
        runComposeUiTest {
            open(offline(isNew = true))
            press("SOS")
            press("Call $INVENTED")

            assertEquals(listOf("tel:$INVENTED"), dialled)
            onNodeWithContentDescription("Back").performClick()
            onNodeWithText("Step 1 of 4").assertIsDisplayed()
        }

    @Test
    fun the_way_back_leads_to_the_same_page() =
        runComposeUiTest {
            open(offline())
            press("Settings")
            press("SOS")
            onNodeWithContentDescription("Back").performClick()

            onNode(hasText("Settings") and hasClickAction()).assertIsSelected()
        }

    @Test
    fun a_phone_without_a_dialler_shows_the_number_to_dial_elsewhere() =
        runComposeUiTest {
            canDial = false
            open(offline())
            press("SOS")
            press("Call $INVENTED")
            onNodeWithText("This phone can't call. Dial $INVENTED on another phone.").assertExists()

            canDial = true
            press("Call $INVENTED")
            onNodeWithText("This phone can't call", substring = true).assertDoesNotExist()
        }

    @Test
    fun a_moving_rider_sees_no_button_and_a_stopped_one_does() =
        runComposeUiTest {
            val device = offline()
            open(device)
            ride(device, speed = 15.0)
            onNodeWithText("SOS").assertDoesNotExist()

            ride(device, speed = 0.0)
            press("SOS")
            press("Call $INVENTED")
            assertEquals(listOf("tel:$INVENTED"), dialled)
        }

    @Test
    fun a_ride_without_a_known_place_still_has_the_button() =
        runComposeUiTest {
            val device = offline()
            open(device)
            CoroutineScope(Dispatchers.Unconfined).launch { device.open().rides.start() }
            waitForIdle()

            onNodeWithText("SOS").assertIsDisplayed()
        }

    @Test
    fun checked_offices_can_be_called_with_their_hours_shown() =
        runComposeUiTest {
            open(
                fakeDevice {
                    json(if (it.url.encodedPath.endsWith("support/numbers")) office(hours = HOURS) else "{}")
                },
            )
            press("SOS")
            onNodeWithText("Open from 9:00 am to 5:00 pm", substring = true).assertExists()
            onNode(hasText("Invented hospital") and hasClickAction()).performScrollTo().performClick()

            assertEquals(listOf("tel:01000000002"), dialled)
        }

    @Test
    fun a_changed_number_arrives_and_stays_for_the_time_without_internet() =
        runTest {
            val storage = MemoryStorage()
            var name = "Old office"
            val book = book(storage) { json(office(name)) }
            assertEquals(emptyList(), book.offices.value)
            book.refresh()
            name = "New office"
            book.refresh()

            val later = book(storage) { throw IOException("no internet") }
            assertFailsWith<ServerRefusal> { later.refresh() }
            assertEquals(listOf("New office"), later.offices.value.map { it.office })
        }

    @Test
    fun a_removed_number_leaves_the_phone() =
        runTest {
            val storage = MemoryStorage()
            var list = office()
            val book = book(storage) { json(list) }
            book.refresh()
            list = "[]"
            book.refresh()

            assertEquals(emptyList(), book(storage) { json(list) }.offices.value)
        }

    @Test
    fun the_days_since_a_check_are_never_below_zero() =
        runTest {
            val book = book { json(office()) }
            book.refresh()
            val office = book.offices.value.single()

            assertEquals(0, office.daysSinceCheck(Instant.parse("2026-12-31T00:00:00Z")))
            assertEquals(0, office.daysSinceCheck(Instant.parse("2027-01-01T23:00:00Z")))
            assertEquals(2, office.daysSinceCheck(Instant.parse("2027-01-03T01:00:00Z")))
        }

    @Test
    fun a_number_keeps_only_what_a_dialler_understands() {
        assertEquals("+8801000000001", cleanNumber(" +880 1000-000001"))
        assertEquals("999", cleanNumber("call 999"))
        assertEquals("", cleanNumber("+"))
        assertEquals("112", builtInSettings(mapOf("emergency.number" to "112")).emergencyNumber())
        assertEquals("999", builtInSettings(mapOf("emergency.number" to "nothing")).emergencyNumber())
    }

    private companion object {
        const val HOURS = """{"from":"09:00:00","to":"17:00:00"}"""
    }
}
