package platform.app

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import platform.app.riding.Seat
import platform.app.riding.TravelChoice
import platform.app.riding.Vehicle
import platform.app.riding.listVehicles
import platform.app.settings.Preferences
import kotlin.test.Test
import kotlin.test.assertEquals

@OptIn(ExperimentalTestApi::class)
class TravelTest : ScreenTest() {
    @Test
    fun the_offered_vehicles_follow_the_setting_and_unknown_names_are_left_out() {
        assertEquals(Vehicle.entries.toList(), builtInSettings(emptyMap()).listVehicles())
        assertEquals(
            listOf(Vehicle.Train, Vehicle.Cng),
            builtInSettings(mapOf("ride.vehicles" to "Train, Rocket,Cng")).listVehicles(),
        )
        assertEquals(emptyList(), builtInSettings(mapOf("ride.vehicles" to "")).listVehicles())
    }

    @Test
    fun a_person_who_never_chose_counts_as_a_driver() {
        assertEquals(null, Preferences().vehicle)
        assertEquals(Seat.Driver, Preferences().seat)
    }

    @Test
    fun the_choice_before_a_ride_is_kept() =
        runComposeUiTest {
            val device = fakeDevice()
            setContent { App(device) }
            waitForIdle()
            listOf("Bus", "I'm a passenger").forEach {
                onNode(hasText(it) and hasClickAction()).performScrollTo().performClick()
                waitForIdle()
            }

            val kept = device.preferences.current.value
            assertEquals(Vehicle.Bus to Seat.Passenger, kept.vehicle to kept.seat)
        }

    @Test
    fun nothing_is_asked_when_no_vehicle_is_offered() =
        runComposeUiTest {
            val device = fakeDevice()
            setContent { TravelChoice(device.preferences, builtInSettings(mapOf("ride.vehicles" to ""))) }
            onNodeWithText("How do you travel?").assertDoesNotExist()
        }
}
