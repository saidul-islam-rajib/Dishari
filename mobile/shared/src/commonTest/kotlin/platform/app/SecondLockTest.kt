package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpMethod
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import io.ktor.http.parseUrlEncodedParameters
import kotlinx.coroutines.runBlocking
import platform.app.account.Session
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

@OptIn(ExperimentalTestApi::class)
class SecondLockTest : ScreenTest() {
    private val sent = mutableListOf<Pair<String, String>>()
    private var isOn = false
    private var backup: String? = null
    private var hasBackup = true
    private var rightCode = "111222"

    private val answer: Answer = { request ->
        val path = request.url.encodedPath.removePrefix("/api/accounts/")
        val body = request.body.toByteArray().decodeToString()
        if (request.method != HttpMethod.Get) sent += path to body
        val isRight = """"code":"$rightCode"""" in body

        when (path) {
            "connect/token" -> {
                val form = body.parseUrlEncodedParameters()
                when {
                    form["grant_type"] != "phone_code" || form["second_code"] == rightCode -> {
                        json("""{ "access_token": "a", "refresh_token": "r" }""")
                    }

                    form["second_code"] == null -> {
                        problem("second_lock.needed", """{ "hasBackup": $hasBackup }""")
                    }

                    else -> {
                        problem("second_lock.wrong")
                    }
                }
            }

            "account" -> {
                json("""{ "id": "a1", "name": "Salma", "number": "+8801700000000" }""")
            }

            "account/age" -> {
                json("""{ "stated": true, "needsGuardian": false }""")
            }

            "account/children" -> {
                json("[]")
            }

            "phones" -> {
                json("""{ "phoneId": "p1" }""")
            }

            "codes" -> {
                json(
                    """{ "requestId": "q${sent.size}", "digits": 6, "channels": ["Sms"], "resendAt": "2020-01-01T00:00:00Z" }""",
                )
            }

            "account/second-lock" -> {
                if (request.method == HttpMethod.Post) {
                    json("""{ "key": "ABCDEF", "address": "otpauth://totp/invented" }""")
                } else {
                    json("""{ "isOn": $isOn, "spareCodesLeft": 9, "backupNumber": ${backup?.let { "\"$it\"" }} }""")
                }
            }

            "account/second-lock/on" -> {
                if (isRight) {
                    json(
                        """{ "codes": ["spare1", "spare2"] }""",
                    ).also { isOn = true }
                } else {
                    problem("second_lock.wrong")
                }
            }

            "account/second-lock/off" -> {
                if (isRight) json("").also { isOn = false } else problem("second_lock.wrong")
            }

            "account/second-lock/backup" -> {
                json("").also { backup = "+8801900000000" }
            }

            else -> {
                json("{}")
            }
        }
    }

    private fun io.ktor.client.engine.mock.MockRequestHandleScope.problem(
        code: String,
        details: String = "{}",
    ) = json("""{ "errors": [{ "code": "$code", "details": $details }] }""", HttpStatusCode.Conflict)

    private fun ComposeUiTest.open(isSignedIn: Boolean) {
        val safe = MemoryStorage()
        if (isSignedIn) runBlocking { Session(safe, fakeServer(answer = answer)).signIn(emptyMap()) }
        setContent { App(fakeDevice(safeStorage = safe, answer = answer)) }
        waitForIdle()
        onNode(hasText("Account") and hasClickAction()).performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.type(
        label: String,
        text: String,
    ) = onNode(hasText(label) and hasSetTextAction()).performScrollTo().performTextReplacement(text)

    private fun ComposeUiTest.shows(text: String) = onNodeWithText(text).performScrollTo().assertExists()

    @Test
    fun a_person_switches_the_second_step_on_and_off_again() =
        runComposeUiTest {
            open(isSignedIn = true)
            press("Set up the second step")
            shows("ABCDEF")
            press("Open my authenticator app")
            onNodeWithText("Switch on the second step").assertIsNotEnabled()
            type("Code from the authenticator app", "000000")
            press("Switch on the second step")
            shows("The second code is wrong. Wait for a new one, or use a spare code.")
            type("Code from the authenticator app", rightCode)
            press("Switch on the second step")

            shows("spare2")
            press("I wrote them down")
            onNodeWithText("spare2").assertDoesNotExist()
            shows("Spare codes left: 9")

            press("Switch off the second step")
            onNodeWithText("Switch off the second step").assertIsNotEnabled()
            type("Code from the authenticator app, or a spare code", "wrong")
            press("Switch off the second step")
            shows("The second code is wrong. Wait for a new one, or use a spare code.")
            type("Code from the authenticator app, or a spare code", " $rightCode ")
            press("Switch off the second step")
            shows("Set up the second step")
        }

    @Test
    fun a_backup_number_agrees_with_a_code() =
        runComposeUiTest {
            isOn = true
            open(isSignedIn = true)
            type("New backup number", "01900000000")
            press("Send me a code")
            assertTrue(""""purpose":"Backup"""" in sent.last().second)
            type("Code", "123456")
            press("Continue")
            assertEquals("account/second-lock/backup", sent.last().first)
            shows("+8801900000000")
        }

    @Test
    fun setting_up_can_be_stopped() =
        runComposeUiTest {
            open(isSignedIn = true)
            press("Set up the second step")
            press("Cancel")
            onNodeWithText("ABCDEF").assertDoesNotExist()
            shows("Set up the second step")
        }

    private fun ComposeUiTest.askForSecondCode() {
        open(isSignedIn = false)
        type("Your mobile number", "01700000000")
        press("Send me a code")
        type("Code", "123456")
        press("Continue")
        shows("This account has a second step. Enter the code from your authenticator app too.")
        onNodeWithText("Continue").assertIsNotEnabled()
    }

    @Test
    fun signing_in_asks_for_the_second_code_too() =
        runComposeUiTest {
            askForSecondCode()
            type("Code from the authenticator app, or a spare code", "000000")
            press("Continue")
            shows("The second code is wrong. Wait for a new one, or use a spare code.")
            type("Code from the authenticator app, or a spare code", rightCode)
            press("Continue")
            shows("Salma")
        }

    @Test
    fun a_lost_app_is_replaced_by_a_code_to_the_backup_number() =
        runComposeUiTest {
            askForSecondCode()
            press("I lost my authenticator app")
            type("Backup number", "01900000000")
            press("Send the code to my backup number")
            assertTrue(""""purpose":"Backup"""" in sent.last().second)
            val asked = "q${sent.size}"
            type("Code sent to the backup number", rightCode)
            press("Continue")
            val form = sent.last { it.first == "connect/token" }.second.parseUrlEncodedParameters()
            assertEquals(asked, form["second_request_id"])
            shows("Salma")
        }

    @Test
    fun without_a_backup_number_the_spare_codes_and_support_are_named() =
        runComposeUiTest {
            hasBackup = false
            askForSecondCode()
            press("I lost my authenticator app")
            shows("Use one of the spare codes you wrote down. If you have none, contact support.")
        }

    @Test
    fun the_authenticator_app_can_be_used_after_all() =
        runComposeUiTest {
            askForSecondCode()
            press("I lost my authenticator app")
            type("Backup number", "01900000000")
            press("Send the code to my backup number")
            press("Use my authenticator app instead")
            type("Code from the authenticator app, or a spare code", rightCode)
            press("Continue")
            val form = sent.last { it.first == "connect/token" }.second.parseUrlEncodedParameters()
            assertEquals(null, form["second_request_id"])
            shows("Salma")
        }
}
