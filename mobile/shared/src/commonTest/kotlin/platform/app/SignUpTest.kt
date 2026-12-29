package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsNotSelected
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performImeAction
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.v2.runComposeUiTest
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration.Companion.minutes

@OptIn(ExperimentalTestApi::class)
class SignUpTest : ScreenTest() {
    private val accounts = FakeAccounts()
    private val safe = MemoryStorage()

    private fun ComposeUiTest.open(
        storage: Storage = MemoryStorage(),
        safeStorage: Storage = safe,
    ): Device {
        val device = fakeDevice(storage, safeStorage, answer = accounts.answer)
        setContent { App(device) }
        onNode(hasText("Account") and hasClickAction()).performClick()
        waitForIdle()
        return device
    }

    private fun ComposeUiTest.press(name: String) {
        onNode(hasText(name) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.type(
        label: String,
        value: String,
    ) = onNode(hasText(label) and hasSetTextAction()).performScrollTo().performTextReplacement(value)

    private fun ComposeUiTest.shows(text: String) = onNodeWithText(text).performScrollTo().assertIsDisplayed()

    private fun ComposeUiTest.askCode() {
        type("Your mobile number", "01700000000")
        press("Send me a code")
    }

    @Test
    fun a_new_person_signs_up_and_out() =
        runComposeUiTest {
            open()
            onNodeWithText("Send me a code").assertIsNotEnabled()
            askCode()
            shows("We sent a code of 6 numbers to 01700000000 in WhatsApp.")
            type("Code", "123 456")
            press("Continue")
            shows("Welcome. What is your name?")
            onNodeWithText("Continue").assertIsNotEnabled()
            type("Name", " Salma ")
            onNode(hasText("Name") and hasSetTextAction()).performImeAction()
            waitForIdle()

            shows("Salma")
            assertTrue("name=Salma" in accounts.find("connect/token").last())
            assertNull(safe.read("sign-up"))

            press("Sign out")
            shows("Send me a code")
            assertNull(safe.read("session"))
        }

    @Test
    fun the_first_answers_are_sent_after_signing_in() =
        runComposeUiTest {
            open()
            assertEquals(0, accounts.find("account/agreements").size)
            accounts.refuse("account/agreements", "request.service_off")
            askCode()
            type("Code", "123456")
            press("Continue")
            type("Name", "Salma")
            press("Continue")
            mainClock.advanceTimeBy(11_000)
            waitForIdle()

            val sent = accounts.find("account/agreements")
            assertEquals(2, sent.size)
            listOf("limits", "privacy", "location").forEach { assertTrue("\"$it\"" in sent.last()) }
        }

    @Test
    fun a_wrong_code_says_how_many_tries_are_left() =
        runComposeUiTest {
            open()
            askCode()
            type("Code", "000000")
            press("Continue")
            shows("The code is wrong. Tries left: 4.")
        }

    @Test
    fun without_an_sms_a_call_and_support_are_offered() =
        runComposeUiTest {
            open()
            askCode()
            shows("Still no code? Call our support: 16000")
            onNodeWithText("app.code_pigeon").assertDoesNotExist()
            press("Call me")
            assertTrue("\"channel\":\"Call\"" in accounts.find("codes/resend").single())
        }

    @Test
    fun the_number_and_whatsapp_come_first() =
        runComposeUiTest {
            open()
            onNodeWithText("WhatsApp").assertIsSelected()
            onNodeWithText("SMS").assertIsNotSelected()
            onNodeWithText("Phone call").assertDoesNotExist()
            askCode()
            assertTrue("\"channel\":null" in accounts.find("codes").single())

            press("Use another number")
            press("SMS")
            onNodeWithText("SMS").assertIsSelected()
            press("Send me a code")
            assertTrue("\"channel\":\"Sms\"" in accounts.find("codes").last())
        }

    @Test
    fun a_person_signs_up_with_an_email() =
        runComposeUiTest {
            accounts.sentBy = "Email"
            accounts.channels = """["Email"]"""
            open()
            press("Use my email instead")
            onNodeWithText("WhatsApp").assertDoesNotExist()
            onNodeWithText("Send me a code").assertIsNotEnabled()
            type("Your email", " salma@example.com ")
            press("Send me a code")

            shows("We sent a code of 6 numbers to salma@example.com by email.")
            val asked = accounts.find("codes").single()
            assertTrue("\"email\":\"salma@example.com\"" in asked)
            assertTrue("\"number\":null" in asked)

            accounts.refuse("codes/resend", "codes.unknown_request")
            press("Send it by email")
            assertTrue("\"email\":\"salma@example.com\"" in accounts.find("codes").last())

            press("Use another email")
            onNodeWithText("salma@example.com").assertExists()
            press("Use my phone number instead")
            onNodeWithText("Your mobile number").assertExists()
        }

    @Test
    fun the_page_follows_a_new_setting_while_it_is_open() =
        runComposeUiTest {
            open()
            onNodeWithText("WhatsApp").assertIsSelected()
            accounts.settings = """{ "codes.order": "Email, Sms, WhatsApp, Call", "codes.whatsapp_on": "false" }"""
            mainClock.advanceTimeBy(301_000)
            waitForIdle()

            onNodeWithText("Your email").assertExists()
            press("Use my phone number instead")
            onNodeWithText("WhatsApp").assertDoesNotExist()
            onNodeWithText("SMS").assertDoesNotExist()
        }

    @Test
    fun another_code_waits_its_time() =
        runComposeUiTest {
            accounts.resendAt = (Clock.System.now() + 10.minutes).toString()
            open()
            askCode()
            onNodeWithText("Call me").assertDoesNotExist()
            onNodeWithText("You can ask for another code in", substring = true).assertExists()
        }

    @Test
    fun a_forgotten_request_becomes_a_new_one() =
        runComposeUiTest {
            open()
            askCode()
            accounts.refuse("codes/resend", "codes.unknown_request")
            press("Send another SMS")
            assertEquals(2, accounts.find("codes").size)
        }

    @Test
    fun an_old_number_needs_the_name_on_it() =
        runComposeUiTest {
            accounts.knownName = "Salma"
            open()
            askCode()
            type("Code", "123456")
            press("Continue")
            shows("There is already an account for 01700000000. Enter the name on it.")
            type("Name", "Karim")
            press("Continue")
            shows("There is already an account for this. Enter the name on it, or say it isn't yours.")
            type("Name", "Salma")
            press("Continue")
            shows("Sign out")
        }

    @Test
    fun a_number_with_another_owner_opens_a_new_account() =
        runComposeUiTest {
            accounts.knownName = "Salma"
            open()
            askCode()
            type("Code", "123456")
            press("Continue")
            press("This account isn't mine")
            onNodeWithText("This account isn't mine").assertDoesNotExist()
            type("Name", "Karim")
            press("Continue")
            shows("Sign out")
            assertTrue("not_my_account=true" in accounts.find("connect/token").last())
        }

    @Test
    fun an_app_closed_while_waiting_goes_on_with_the_code() =
        runComposeUiTest {
            safe.write("sign-up", """{ "number": "01700000000", "requestId": "q9", "digits": 6, "code": "123" }""")
            open()
            shows("We sent a code of 6 numbers to 01700000000.")
            press("Use another number")
            onNodeWithText("01700000000").assertExists()
        }

    @Test
    fun offline_everything_typed_stays() =
        runComposeUiTest {
            open()
            accounts.isOnline = false
            askCode()
            shows("There is no internet right now. Try again when you are connected.")
            onNodeWithText("Send me a code").assertIsNotEnabled()
            accounts.isOnline = true
            mainClock.advanceTimeBy(60_000)
            waitForIdle()
            press("Send me a code")
            type("Code", "123456")
            accounts.isOnline = false
            press("Continue")
            shows("There is no internet right now. Try again when you are connected.")
            onNodeWithText("123456").assertExists()
        }

    @Test
    fun a_forgotten_phone_registers_again() =
        runComposeUiTest {
            open()
            accounts.refuse("codes", "phones.not_recognised")
            askCode()
            shows("We sent a code of 6 numbers to 01700000000 in WhatsApp.")
            assertEquals(2, accounts.find("phones").size)
        }

    @Test
    fun a_session_ended_elsewhere_is_explained() =
        runComposeUiTest {
            safe.write("session", """{ "refresh": "r0" }""")
            accounts.refuse("connect/token", "sessions.ended")
            open()
            shows("You were signed out. Sign in again.")
        }

    @Test
    fun signing_out_offline_keeps_the_session() =
        runComposeUiTest {
            safe.write("session", """{ "refresh": "r0", "account": { "id": "a1", "name": "Salma" } }""")
            accounts.isOnline = false
            open()
            shows("Salma")
            press("Sign out on all phones")
            shows("There is no internet right now. Try again when you are connected.")
            shows("Salma")
        }
}
