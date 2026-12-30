package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import platform.app.account.SafetyFacts
import platform.app.account.SafetyStep
import platform.app.account.checkSteps
import platform.app.emergency.BloodGroup
import platform.app.emergency.ContactState
import platform.app.emergency.EmergencyContact
import platform.app.emergency.MedicalCard
import platform.app.location.Access
import platform.app.settings.Preferences
import platform.app.signals.SignalWay
import kotlin.test.Test
import kotlin.test.assertEquals

@OptIn(ExperimentalTestApi::class)
class SafetyCheckupTest : ScreenTest() {
    private val nothing =
        SafetyFacts(emptyList(), Preferences(signals = setOf(SignalWay.Text)), false, Access.NotAsked, null)
    private val everything =
        SafetyFacts(
            listOf(contact(ContactState.Agreed)),
            Preferences(),
            true,
            Access.Exact,
            MedicalCard(blood = BloodGroup.OPositive),
        )

    private fun contact(state: ContactState) = EmergencyContact("c1", "Tuli", "+8801000000000", state)

    private fun SafetyFacts.count(vararg settings: Pair<String, String>) =
        checkSteps(builtInSettings(mapOf(*settings))).values.let { steps -> steps.count { it } to steps.size }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.openAccount() {
        setContent { App(fakeDevice()) }
        waitForIdle()
        onNode(hasText("Account") and hasClickAction()).performClick()
        waitForIdle()
    }

    @Test
    fun each_finished_step_raises_the_number() {
        assertEquals(0 to 4, nothing.count())
        assertEquals(1 to 4, nothing.copy(contacts = everything.contacts).count())
        assertEquals(1 to 4, nothing.copy(preferences = Preferences()).count())
        assertEquals(1 to 4, nothing.copy(card = everything.card).count())
        assertEquals(4 to 4, everything.count())
    }

    @Test
    fun half_done_steps_stay_open() {
        assertEquals(3 to 4, everything.copy(contacts = listOf(contact(ContactState.Waiting))).count())
        assertEquals(3 to 4, everything.copy(access = Access.Rough).count())
        assertEquals(3 to 4, everything.copy(isLocationAllowed = false).count())
    }

    @Test
    fun a_step_that_is_switched_off_does_not_count() {
        val steps = nothing.checkSteps(builtInSettings(mapOf("medical.is_on" to "false")))
        assertEquals(SafetyStep.entries - SafetyStep.Medical, steps.keys.toList())
    }

    @Test
    fun an_open_step_leads_to_its_page() =
        runComposeUiTest {
            openAccount()
            onNodeWithText("1 of 4 done").assertExists()
            press("Medical card")
            onNodeWithText("Save on this phone").assertExists()
            onNode(hasContentDescription("Back")).performClick()
            waitForIdle()
            press("Emergency contact")
            onNodeWithText("1 of 4 done").assertExists()
            press("Exact location")
            onNodeWithText("Keep the screen on while riding").assertExists()
        }
}
