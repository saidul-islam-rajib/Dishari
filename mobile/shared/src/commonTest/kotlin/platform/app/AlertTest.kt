package platform.app

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.platform.UriHandler
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpMethod
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.account.Session
import platform.app.emergency.AlertBox
import platform.app.emergency.AlertPlace
import platform.app.emergency.AlertSource
import platform.app.emergency.ContactBook
import platform.app.emergency.MessageState
import platform.app.reporting.LaterSending
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

@OptIn(ExperimentalTestApi::class, ExperimentalCoroutinesApi::class)
class AlertTest : ScreenTest() {
    private val sent = mutableListOf<String>()
    private val dialled = mutableListOf<String>()
    private val asked = mutableListOf<Boolean?>()
    private val safe = MemoryStorage()
    private var isOnline = true
    private var refusal: Pair<HttpStatusCode, String>? = null
    private var state = "Sent"
    private var hasContact = true
    private var time = Instant.parse("2027-01-01T00:00:00Z")
    private val place = AlertPlace(23.75, 90.39, 8.0, time, 90.0, "On Invented Road")

    private val later =
        object : LaterSending {
            override fun ask(onFreeNetworkOnly: Boolean) {
                asked += onFreeNetworkOnly
            }

            override fun rest() {
                asked += null
            }
        }

    private val dialler =
        object : UriHandler {
            override fun openUri(uri: String) {
                dialled += uri
            }
        }

    private val answer: Answer = answer@{ request ->
        val path = request.url.encodedPath.removePrefix("/api/")
        val messages = if (hasContact) """[{ "contactId": "c1", "name": "Tuli", "state": "$state" }]""" else "[]"
        if (!isOnline) throw IOException("no internet")

        when {
            path == "accounts/connect/token" -> {
                json("""{ "access_token": "a", "refresh_token": "r" }""")
            }

            path.startsWith("support/alerts") -> {
                if (request.method == HttpMethod.Post) sent += request.body.toByteArray().decodeToString()
                refusal?.let { (status, code) -> return@answer json("""{ "errors": [{ "code": "$code" }] }""", status) }
                json("""{ "id": "x", "messages": $messages }""")
            }

            path == "support/contacts" -> {
                json(
                    """[{ "id": "c1", "name": "Tuli", "number": "+8801800000000", "state": "Agreed" }]""",
                )
            }

            else -> {
                json("{}")
            }
        }
    }

    private fun signIn() = Session(safe, fakeServer(answer = answer)).also { runBlocking { it.signIn(emptyMap()) } }

    private fun box(session: Session = signIn()) =
        AlertBox(safe, session, MutableStateFlow(builtInSettings()), later, 10) { time }

    private fun TestScope.follow(box: AlertBox) {
        backgroundScope.launch { box.keepSent() }
        runCurrent()
    }

    private fun TestScope.wait(seconds: Int) {
        time += seconds.seconds
        advanceTimeBy(seconds.seconds)
        runCurrent()
    }

    private fun ComposeUiTest.open() {
        setContent {
            CompositionLocalProvider(LocalUriHandler provides dialler) {
                App(fakeDevice(safeStorage = safe, answer = answer))
            }
        }
        waitForIdle()
        press("SOS")
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performClick()
        waitForIdle()
    }

    @Test
    fun an_alert_is_sent_after_a_second_tap_and_shows_who_was_told() =
        runComposeUiTest {
            signIn()
            open()
            press("Tell my contacts and the team")
            assertTrue(sent.isEmpty())
            press("Send the alert")
            waitUntil { sent.isNotEmpty() }
            waitForIdle()
            assertTrue(""""source":"Button"""" in sent.single())
            onNodeWithText("Your alert arrived.", substring = true).assertExists()
            onNodeWithText("Told").assertExists()
            press("Close this alert")
            onNodeWithText("Tell my contacts and the team").assertExists()
        }

    @Test
    fun a_cancelled_question_sends_nothing() =
        runComposeUiTest {
            signIn()
            open()
            press("Tell my contacts and the team")
            press("Not now")
            onNodeWithText("Send an alert now?").assertDoesNotExist()
            assertTrue(sent.isEmpty())
        }

    @Test
    fun a_contact_who_was_not_told_can_be_called() =
        runComposeUiTest {
            state = "Failed"
            runTest { ContactBook(safe, signIn(), 1).refresh() }
            open()
            press("Tell my contacts and the team")
            press("Send the alert")
            waitUntil { sent.isNotEmpty() }
            waitForIdle()
            onNode(hasText("Not told. Tap to call.") and hasClickAction()).performScrollTo().performClick()
            assertEquals(listOf("tel:+8801800000000"), dialled)
        }

    @Test
    fun without_contacts_and_without_an_account_the_app_says_so() =
        runComposeUiTest {
            open()
            onNodeWithText("Sign in to tell your emergency contacts", substring = true).assertExists()
            onNodeWithText("Tell my contacts and the team").assertDoesNotExist()
        }

    @Test
    fun nobody_to_tell_is_said() =
        runComposeUiTest {
            hasContact = false
            signIn()
            open()
            press("Tell my contacts and the team")
            press("Send the alert")
            waitUntil { sent.isNotEmpty() }
            waitForIdle()
            onNodeWithText("No emergency contact has agreed yet", substring = true).assertExists()
        }

    @Test
    fun an_alert_without_internet_leaves_later_with_the_same_id_and_first_time() =
        runTest {
            val session = signIn()
            isOnline = false
            box(session).raise(AlertSource.Crash, place, "en")
            val box = box(session)
            follow(box)
            assertFalse(assertNotNull(box.current.value).isReceived)
            assertEquals(false, asked.last())

            isOnline = true
            wait(10)
            assertEquals(1, sent.size)
            assertTrue("On Invented Road" in sent.single())
            assertTrue("2027-01-01T00:00:00Z" in sent.single())
            assertTrue(assertNotNull(box.current.value).isReceived)
            assertNull(asked.last())
            wait(60)
            assertEquals(1, sent.size)
        }

    @Test
    fun a_waiting_message_is_followed_until_it_was_sent() =
        runTest {
            state = "Waiting"
            val box = box()
            follow(box)
            box.raise(AlertSource.Button, null, "en")
            runCurrent()
            assertEquals(
                MessageState.Waiting,
                box.current.value
                    ?.messages
                    ?.single()
                    ?.state,
            )

            state = "Sent"
            wait(10)
            assertEquals(
                MessageState.Sent,
                box.current.value
                    ?.messages
                    ?.single()
                    ?.state,
            )
            assertEquals(1, sent.size)
        }

    @Test
    fun a_second_alert_while_one_is_open_changes_nothing() {
        val box = box()
        box.raise(AlertSource.Button, null, "en")
        val first = box.current.value
        box.raise(AlertSource.Crash, place, "en")
        assertEquals(first, box.current.value)
    }

    @Test
    fun a_refused_alert_stops_and_says_why() =
        runTest {
            refusal = HttpStatusCode.TooManyRequests to "alerts.too_many"
            val box = box()
            box.raise(AlertSource.Button, null, "en")
            follow(box)
            wait(60)
            assertEquals(1, sent.size)
            assertEquals(
                "alerts.too_many",
                box.current.value
                    ?.refusals
                    ?.single()
                    ?.code,
            )
        }

    @Test
    fun a_busy_server_is_asked_again() =
        runTest {
            refusal = HttpStatusCode.TooManyRequests to "requests.too_many"
            val box = box()
            box.raise(AlertSource.Button, null, "en")
            follow(box)
            refusal = null
            wait(10)
            assertEquals(2, sent.size)
            assertTrue(assertNotNull(box.current.value).isReceived)
        }

    @Test
    fun an_alert_too_old_to_help_is_dropped() =
        runTest {
            val session = signIn()
            isOnline = false
            val box = box(session)
            box.raise(AlertSource.Button, null, "en")
            time += 13.hours
            follow(box)
            assertNull(box.current.value)
            assertNull(box(session).current.value)
        }
}
