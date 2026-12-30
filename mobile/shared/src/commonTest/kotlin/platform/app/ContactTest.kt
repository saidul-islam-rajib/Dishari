package platform.app

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.platform.UriHandler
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
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.account.Session
import platform.app.connection.ServerRefusal
import platform.app.emergency.ContactBook
import platform.app.emergency.ContactState
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertTrue

@OptIn(ExperimentalTestApi::class)
class ContactTest : ScreenTest() {
    private val sent = mutableListOf<Pair<String, String>>()
    private val dialled = mutableListOf<String>()
    private val safe = MemoryStorage()
    private val sms = FakeSms()
    private var isOnline = true
    private var isAnswerLost = false
    private var problem: String? = null
    private var number = """"number": "+8801700000000","""
    private var listed = "[]"

    private val dialler =
        object : UriHandler {
            override fun openUri(uri: String) {
                dialled += uri
            }
        }

    private fun describe(
        state: String,
        id: String = "c1",
        name: String = "Tuli",
        hasOpenCode: Boolean = state == "Waiting",
    ) = """{ "id": "$id", "name": "$name", "number": "+8801800000000", "state": "$state",
        "hasOpenCode": $hasOpenCode }"""

    private val answer: Answer = answer@{ request ->
        val path = request.url.encodedPath.removePrefix("/api/")
        if (!isOnline) throw IOException("no internet")

        if (path.startsWith("support/contacts") && request.method != HttpMethod.Get) {
            sent += path to request.body.toByteArray().decodeToString()
            if (isAnswerLost) throw IOException("lost")
            problem?.let {
                return@answer json("""{ "errors": [{ "code": "$it" }] }""", HttpStatusCode.Conflict)
            }
        }

        when (path) {
            "accounts/connect/token" -> json("""{ "access_token": "a", "refresh_token": "r" }""")
            "accounts/account" -> json("""{ "id": "a1", $number "name": "Salma" }""")
            "accounts/account/age" -> json("""{ "stated": true }""")
            "accounts/account/children", "accounts/account/permissions" -> json("[]")
            "support/contacts/agree" -> json(describe("Agreed"))
            "support/contacts/ask-again" -> json(describe("Waiting"))
            "support/contacts" -> json(if (request.method == HttpMethod.Get) listed else describe("Waiting"))
            else -> json("{}")
        }
    }

    private fun signIn(): Session {
        val session = Session(safe, fakeServer(answer = answer))
        runBlocking { session.signIn(emptyMap()) }
        return session
    }

    private fun ComposeUiTest.open(tab: String = "Account") {
        setContent {
            CompositionLocalProvider(LocalUriHandler provides dialler) {
                App(fakeDevice(safeStorage = safe, sms = sms, answer = answer))
            }
        }
        waitForIdle()
        onNode(hasText(tab) and hasClickAction()).performClick()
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
    fun a_contact_is_asked_and_agrees_with_the_code() =
        runComposeUiTest {
            signIn()
            open()
            onNodeWithText("Ask this person").performScrollTo().assertIsNotEnabled()
            type("Name of the contact", " Tuli ")
            type("Mobile number of the contact", " 01800000000 ")
            press("Ask this person")
            assertEquals("support/contacts", sent.last().first)
            assertTrue(""""name":"Tuli","number":"01800000000","language":"en"""" in sent.last().second)
            onNodeWithText("Not agreed yet").assertExists()

            type("Code from Tuli", "12a3")
            onNodeWithText("Tuli agrees").performScrollTo().assertIsNotEnabled()
            type("Code from Tuli", "4567")
            press("Tuli agrees")
            assertEquals("support/contacts/agree" to """{"id":"c1","code":"123456"}""", sent.last())
            onNodeWithText("Agreed").assertExists()
            onNodeWithText("Code from Tuli").assertDoesNotExist()
        }

    @Test
    fun an_old_code_leads_to_a_new_message() =
        runComposeUiTest {
            listed = "[${describe("Waiting", hasOpenCode = false)}]"
            signIn()
            open()
            onNodeWithText("Code from Tuli").assertDoesNotExist()
            press("Send Tuli a new message")
            assertEquals("support/contacts/ask-again" to """{"id":"c1","language":"en"}""", sent.last())
            onNodeWithText("Code from Tuli").assertExists()
        }

    @Test
    fun a_contact_who_said_no_is_shown_and_can_be_removed() =
        runComposeUiTest {
            listed = "[${describe("Stopped")}]"
            signIn()
            open()
            onNodeWithText("Said no").assertExists()
            press("Remove Tuli")
            assertEquals("support/contacts/remove" to """{"id":"c1"}""", sent.last())
            onNodeWithText("Said no").assertDoesNotExist()
        }

    @Test
    fun a_refusal_is_explained_and_the_text_stays() =
        runComposeUiTest {
            problem = "contacts.stopped_before"
            signIn()
            open()
            type("Name of the contact", "Tuli")
            type("Mobile number of the contact", "01800000000")
            press("Ask this person")
            onNodeWithText("This person said no.", substring = true).assertExists()
            onNodeWithText("01800000000").assertExists()
        }

    @Test
    fun a_full_list_or_a_missing_number_takes_no_new_contact() =
        runComposeUiTest {
            listed = (1..5).joinToString(prefix = "[", postfix = "]") { describe("Agreed", "c$it", "Friend $it") }
            signIn()
            open()
            onNodeWithText("Ask this person").assertDoesNotExist()
            onNodeWithText("You have as many emergency contacts as possible.", substring = true).assertExists()
        }

    @Test
    fun without_a_confirmed_number_nobody_can_be_asked() =
        runComposeUiTest {
            number = ""
            signIn()
            open()
            onNodeWithText("Ask this person").assertDoesNotExist()
            onNodeWithText("so that your contact knows who asks", substring = true).assertExists()
        }

    @Test
    fun only_agreed_contacts_can_be_called_without_internet() =
        runComposeUiTest {
            listed = "[${describe("Agreed")}, ${describe("Waiting", "c2", "Rafi")}]"
            runTest { ContactBook(safe, signIn(), 1).refresh() }
            isOnline = false
            open("SOS")
            onNodeWithText("Rafi").assertDoesNotExist()
            press("Tuli")
            assertEquals(listOf("tel:+8801800000000"), dialled)
        }

    @Test
    fun a_lost_answer_asks_with_the_same_id_again() =
        runTest {
            val book = ContactBook(safe, signIn(), 1)
            isAnswerLost = true
            assertFailsWith<ServerRefusal> { book.ask("Tuli", "01800000000", "en") }
            assertFailsWith<ServerRefusal> { book.ask("Tuli", "01900000000", "en") }
            isAnswerLost = false
            book.ask("Tuli", "01800000000", "en")
            assertEquals(sent.first().second, sent.last().second)
            assertTrue(sent[1].second.take(20) != sent[0].second.take(20))
            book.ask("Tuli", "01800000000", "en")
            assertTrue(sent.last().second != sent.first().second)
        }

    @Test
    fun a_contact_removed_on_another_phone_disappears_after_a_refusal() =
        runTest {
            listed = "[${describe("Waiting")}]"
            val book = ContactBook(safe, signIn(), 1)
            book.refresh()
            listed = "[]"
            problem = "contacts.unknown"
            assertFailsWith<ServerRefusal> { book.agree(book.all.value.single(), "123456") }
            assertTrue(book.all.value.isEmpty())
        }

    @Test
    fun contacts_are_known_after_a_restart_but_not_after_signing_out() =
        runTest {
            listed = "[${describe("Agreed")}]"
            val session = signIn()
            ContactBook(safe, session, 1).refresh()
            isOnline = false
            assertEquals(
                ContactState.Agreed,
                ContactBook(safe, session, 1)
                    .all.value
                    .single()
                    .state,
            )
            isOnline = true
            session.signOut()
            assertTrue(ContactBook(safe, session, 1).all.value.isEmpty())
        }

    @Test
    fun the_phone_is_allowed_to_send_messages_once_there_is_a_contact() =
        runComposeUiTest {
            listed = "[${describe("Agreed")}]"
            signIn()
            open()
            onNodeWithText("the app opens a ready message", substring = true).assertExists()
            press("Let this phone send the message")
            onNodeWithText("this phone sends the message to your contacts by SMS", substring = true).assertExists()
            onNodeWithText("Let this phone send the message").assertDoesNotExist()
        }
}
