package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertCountEquals
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import platform.app.holemap.Place
import platform.app.looks.TextSize
import platform.app.riding.Facing
import platform.app.riding.Fix
import platform.app.riding.RideMoment
import platform.app.riding.Seat
import platform.app.riding.Warning
import platform.app.riding.WarningKind
import platform.app.riding.next
import platform.app.settings.Preferences
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.time.Duration.Companion.seconds

private const val SECONDS = 6

@OptIn(ExperimentalTestApi::class)
class RideScreenTest : ScreenTest() {
    private val start = Place(23.75, 90.38)
    private var elapsed = 100.seconds
    private val index =
        """{"cellDegrees":0.02,"area":[{"latitude":23,"longitude":90},{"latitude":24,"longitude":90},""" +
            """{"latitude":24,"longitude":91},{"latitude":23,"longitude":91}],"types":"1","conditions":[],"cells":[{"key":"1187_4519","version":"1"}]}"""
    private val types =
        """[{"key":"pothole","on":true,"canBeMuted":false,"texts":{"en":{"name":"Pothole",""" +
            """"warning":"Pothole ahead, slow down","several":"Potholes ahead, slow down"}}}]"""

    private fun open(
        test: ComposeUiTest,
        preferences: Preferences = Preferences(),
        metres: Double? = 250.0,
    ): Device {
        val holes =
            metres?.let { start.moved(0.0, it) }?.let {
                """{"id":"1","type":"pothole","latitude":${it.latitude},"longitude":${it.longitude}}"""
            }
        val device =
            fakeDevice(elapsed = { elapsed }) {
                val path = it.url.encodedPath
                when {
                    path.endsWith("danger-types") -> json(types)

                    path.endsWith(
                        "cells",
                    ) -> json("""[{"key":"1187_4519","version":"1","dangers":[${holes.orEmpty()}]}]""")

                    path.endsWith("hole-map") -> json(index)

                    else -> json("{}")
                }
            }
        device.preferences.change(preferences)
        test.setContent { App(device) }
        test.waitForIdle()
        return device
    }

    private fun ComposeUiTest.ride(
        device: Device,
        place: Place = start,
        speed: Double = 15.0,
    ) {
        CoroutineScope(Dispatchers.Unconfined).launch {
            val rides = device.open().rides
            rides.start()
            repeat(SECONDS) {
                elapsed += 1.seconds
                val from = place.moved(180.0, speed * (SECONDS - 1 - it))
                rides.take(Fix(from, 4.0, elapsed, speed, direction = 0.0))
            }
            rides.check()
        }
        waitForIdle()
    }

    private fun warning(
        metres: Double,
        kind: WarningKind = WarningKind.Full,
        dangers: Set<String> = setOf("1"),
    ) = RideMoment(null, Warning("pothole", false, kind, metres, dangers))

    private fun ahead(vararg metres: Pair<String, Double>) = RideMoment(null, ahead = mapOf(*metres))

    @Test
    fun the_distance_goes_down_until_the_danger_is_passed() {
        val far = null.next(warning(312.0))!!
        assertEquals(310, far.shownMetres)
        assertEquals(0f, far.closeness)

        val near = far.next(ahead("1" to 156.0, "2" to 20.0))!!
        assertEquals(160, near.shownMetres)
        assertEquals(0.5f, near.closeness)

        val again = near.next(warning(78.0, WarningKind.Repeat))!!
        assertEquals(312.0, again.startMetres)
        assertEquals(10, again.next(ahead("1" to 2.0))!!.shownMetres)
        assertNull(again.next(ahead("2" to 20.0)))
        assertNull(null.next(ahead("1" to 20.0)))
    }

    @Test
    fun the_nearest_of_several_counts_and_another_danger_starts_again() {
        val both = null.next(warning(200.0, dangers = setOf("1", "2")))
        assertEquals(90.0, both.next(ahead("1" to 90.0, "2" to 120.0))?.metres)
        assertEquals(120.0, both.next(ahead("2" to 120.0))?.metres)

        val other = both.next(warning(150.0, dangers = setOf("3")))!!
        assertEquals(150.0, other.startMetres)
        assertEquals(1f, Facing("pothole", false, setOf("1"), 0.0).closeness)
    }

    @Test
    fun a_ride_without_a_danger_near_says_to_watch_the_road() =
        runComposeUiTest {
            ride(open(this, metres = 900.0))

            onNodeWithText("Warnings are on").assertIsDisplayed()
            onNodeWithText("Watch the road. The app can't know every hole.").assertIsDisplayed()
            onNodeWithText("54", substring = true).assertIsDisplayed()
            onNodeWithText("Account").assertDoesNotExist()
        }

    @Test
    fun a_warning_fills_the_screen_and_only_the_end_of_the_ride_can_be_pressed() =
        runComposeUiTest {
            val device = open(this)
            ride(device)

            onNodeWithText("250", substring = true).assertIsDisplayed()
            onNodeWithText("Pothole ahead, slow down").assertIsDisplayed()
            onNodeWithContentDescription("Pothole").assertIsDisplayed()
            onAllNodes(hasClickAction()).assertCountEquals(1)

            onNodeWithText("End ride").performClick()
            onNodeWithText("Pothole ahead, slow down").assertDoesNotExist()
            onNode(hasText("Account") and hasClickAction()).assertIsDisplayed()
        }

    @Test
    fun only_a_passenger_can_open_a_report_during_a_ride() =
        runComposeUiTest {
            val device = open(this, metres = 900.0)
            ride(device)
            onNodeWithText("Report a danger").assertDoesNotExist()

            device.preferences.change(
                device.preferences.current.value
                    .copy(seat = Seat.Passenger),
            )
            waitForIdle()
            onNodeWithText("Report a danger").performClick()
            waitForIdle()
            onNodeWithText("Watch the road. The app can't know every hole.").assertDoesNotExist()
            onNodeWithText("Back to the ride").assertExists()
        }

    @Test
    fun the_map_can_be_opened_during_a_ride_and_a_warning_still_comes_first() =
        runComposeUiTest {
            val device = open(this, metres = 900.0)
            ride(device)
            onNodeWithContentDescription("Show the map").performClick()
            onNodeWithText("Back to the ride").assertIsDisplayed()
            onNode(hasText("Account") and hasClickAction()).assertIsDisplayed()

            ride(device, start.moved(0.0, 700.0))
            onNodeWithText("Pothole ahead, slow down").assertIsDisplayed()

            ride(device, start.moved(0.0, 1000.0))
            onNodeWithText("Back to the ride").performClick()
            onNodeWithText("Watch the road. The app can't know every hole.").assertIsDisplayed()
        }

    @Test
    fun a_warning_can_be_read_with_the_largest_text() =
        runComposeUiTest {
            ride(open(this, Preferences(textSize = TextSize.Largest)))

            onNodeWithText("250", substring = true).assertIsDisplayed()
            onNodeWithText("End ride").assertIsDisplayed().performClick()
        }

    @Test
    fun a_place_without_a_saved_map_never_says_that_warnings_are_on() =
        runComposeUiTest {
            ride(open(this), Place(24.5, 91.5))

            onNodeWithText("Warnings are on").assertDoesNotExist()
            onNodeWithText("No warnings available here").assertIsDisplayed()
        }
}
