package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpMethod
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.coroutines.runBlocking
import platform.app.account.Session
import platform.app.files.fingerprintOf
import platform.app.files.fingerprintOfParts
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

@OptIn(ExperimentalTestApi::class)
class AgeTest : ScreenTest() {
    private val sent = mutableListOf<Pair<String, String>>()
    private var age = """{ "stated": false }"""
    private var account = """{ "id": "a1", "name": "Salma", "number": "+8801700000000" }"""
    private var numberProblem: String? = null
    private var isWrongDate = false
    private var children = "[]"

    private val answer: Answer = { request ->
        val path = request.url.encodedPath.removePrefix("/api/accounts/")
        val body = request.body.toByteArray().decodeToString()
        if (request.method != HttpMethod.Get) sent += path to body

        when {
            path == "connect/token" -> {
                json("""{ "access_token": "a", "refresh_token": "r" }""")
            }

            path == "account" -> {
                json(account)
            }

            path == "account/number" -> {
                numberProblem
                    ?.let { json("""{ "errors": [{ "code": "$it" }] }""", HttpStatusCode.Conflict) }
                    ?: json("").also { account = """{ "id": "a1", "name": "Salma", "number": "+8801800000000" }""" }
            }

            path == "account/age" && request.method == HttpMethod.Post -> {
                if (isWrongDate) {
                    json("""{ "errors": [{ "code": "request.unreadable" }] }""", HttpStatusCode.BadRequest)
                } else {
                    json("""{ "stated": true, "needsGuardian": true }""")
                }
            }

            path == "account/age" -> {
                json(age)
            }

            path == "account/guardian" -> {
                json("""{ "stated": true, "needsGuardian": false }""")
            }

            path == "account/children" -> {
                json(children)
            }

            path == "phones" -> {
                json("""{ "phoneId": "p1" }""")
            }

            path == "codes" -> {
                json(
                    """{ "requestId": "q1", "digits": 6, "channels": ["Sms"], "resendAt": "2020-01-01T00:00:00Z" }""",
                )
            }

            else -> {
                json("{}")
            }
        }
    }

    private fun ComposeUiTest.open() {
        val safe = MemoryStorage()
        runBlocking { Session(safe, fakeServer(answer = answer)).signIn(emptyMap()) }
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
    ) = onNodeWithText(label).performScrollTo().performTextInput(text)

    @Test
    fun a_young_person_gives_the_birth_date_and_the_guardian_agrees() =
        runComposeUiTest {
            open()
            onNodeWithText("Save").assertIsNotEnabled()
            type("Day", "3")
            type("Month", "a7")
            type("Year", "2012")
            press("Save")
            assertEquals("account/age" to """{"birthDate":"2012-07-03"}""", sent.last())

            type("Your guardian's mobile number", " 01700000000 ")
            press("Send the code to my guardian")
            assertTrue(""""number":"01700000000"""" in sent.last().second)
            assertTrue(""""purpose":"Guardian"""" in sent.last().second)
            press("Use another number")
            type("Your guardian's mobile number", "01800000000")
            press("Send the code to my guardian")
            type("Code", "123456")
            press("My guardian agrees")
            assertEquals("account/guardian", sent.last().first)
            assertTrue(""""requestId":"q1","code":"123456"""" in sent.last().second)
            onNodeWithText("Your guardian").assertDoesNotExist()
        }

    @Test
    fun somebody_with_only_an_email_confirms_a_number_first() =
        runComposeUiTest {
            account = """{ "id": "a1", "name": "Salma", "email": "salma@example.com" }"""
            numberProblem = "accounts.number_in_use"
            open()
            onNodeWithText("salma@example.com").assertExists()
            onNodeWithText("Day").assertDoesNotExist()
            type("Your mobile number", " 01800000000 ")
            press("Send me a code")
            assertTrue(""""number":"01800000000"""" in sent.last().second)
            assertTrue("Guardian" !in sent.last().second)
            type("Code", "123456")
            press("Continue")
            onNodeWithText("Another account already uses this number.").assertExists()

            numberProblem = null
            press("Use another number")
            type("Your mobile number", "01900000000")
            press("Send me a code")
            type("Code", "123456")
            press("Continue")
            assertEquals("account/number", sent.last().first)
            onNodeWithText("+8801800000000").assertExists()
            onNodeWithText("Day").performScrollTo().assertExists()
        }

    @Test
    fun a_date_that_does_not_exist_is_explained() =
        runComposeUiTest {
            isWrongDate = true
            open()
            type("Day", "31")
            type("Month", "2")
            type("Year", "2000")
            press("Save")
            onNodeWithText("Enter your real birth date.").assertExists()
        }

    @Test
    fun a_guardian_sees_the_children_and_can_stop() =
        runComposeUiTest {
            age = """{ "stated": true }"""
            children = """[{ "accountId": "c1", "name": "Tuli" }, { "accountId": "c2" }]"""
            open()
            onNodeWithText("You agreed that a young person sends pictures and videos.").assertExists()
            press("Stop agreeing for Tuli")
            assertEquals("account/children/stop" to """{"accountId":"c1"}""", sent.last())
            onNodeWithText("Tuli", substring = true).assertDoesNotExist()
        }

    @Test
    fun fingerprints_are_the_agreed_hash() {
        val empty = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"
        assertEquals(empty, fingerprintOf(ByteArray(0)))
        assertEquals(
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            fingerprintOf("abc".encodeToByteArray()),
        )
        assertEquals(fingerprintOf(empty.hexToByteArray()), fingerprintOfParts(listOf(empty)))
    }
}
