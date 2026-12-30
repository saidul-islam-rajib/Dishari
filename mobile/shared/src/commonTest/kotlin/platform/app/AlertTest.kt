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
import kotlinx.datetime.TimeZoneContext
import kotlinx.io.IOException
import platform.app.account.Session
import platform.app.emergency.AlertBox
import platform.app.emergency.AlertPlace
import platform.app.emergency.AlertSource
import platform.app.emergency.AlertWords
import platform.app.emergency.ContactBook
import platform.app.emergency.ContactState
import platform.app.emergency.EmergencyContact
import platform.app.emergency.MessageState
import platform.app.emergency.RaisedAlert
import platform.app.emergency.ReadyMessage
import platform.app.emergency.SmsRight
import platform.app.files.BuiltInFiles
import platform.app.reporting.LaterSending
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.minutes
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
    private var isTeamThere = true
    private var time = Instant.parse("2027-01-01T00:00:00Z")
    private val place = AlertPlace(23.75, 90.39, 8.0, time, 90.0, "On Invented Road")

    private val sms = FakeSms(SmsRight.NotPossible)
    private val contacts =
        MutableStateFlow(
            listOf(
                EmergencyContact("c1", "Tuli", "+8801800000000", ContactState.Agreed),
                EmergencyContact("c2", "Rafi", "+8801900000000", ContactState.Agreed),
                EmergencyContact("c3", "Mina", "+8801600000000", ContactState.Waiting),
            ),
        )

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
                json("""{ "id": "x", "messages": $messages, "isTeamThere": $isTeamThere }""")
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
        AlertBox(
            safe,
            session,
            contacts,
            sms,
            { "text of ${it.source}" },
            MutableStateFlow(builtInSettings()),
            later,
            10,
        ) { time }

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
                App(fakeDevice(safeStorage = safe, sms = sms, answer = answer))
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
            onNodeWithText("Tell my contacts and the team").performScrollTo()
            press("Tell my contacts and the team")
            assertTrue(sent.isEmpty())
            press("Send the alert")
            waitUntil { sent.isNotEmpty() }
            waitForIdle()
            assertTrue(""""source":"Button"""" in sent.single())
            onNodeWithText("Your alert arrived.", substring = true).assertExists()
            onNodeWithText("Told").assertExists()
            onNodeWithText("Nobody from our team", substring = true).assertDoesNotExist()
            onNodeWithText("Close this alert").performScrollTo()
            press("Close this alert")
            onNodeWithText("Tell my contacts and the team").assertExists()
        }

    @Test
    fun a_crash_belongs_to_a_new_alert_only_after_a_while() {
        val box = box()
        box.raise(AlertSource.Button, place, "en")
        val first = box.current.value
        time += 9.minutes
        box.raise(AlertSource.Crash, place, "en")
        assertEquals(first, box.current.value)
        time += 1.minutes
        box.raise(AlertSource.Button, place, "en")
        assertEquals(first, box.current.value)
        box.raise(AlertSource.Crash, place, "en")
        assertEquals(AlertSource.Crash, box.current.value?.source)
    }

    @Test
    fun a_secret_alert_leaves_by_internet_only_and_ends_by_itself() =
        runTest {
            sms.right.value = SmsRight.Given
            val session = signIn()
            val box = box(session)
            isOnline = false
            box.raise(AlertSource.Secret, place, "en")
            box.raise(AlertSource.Secret, place, "en")
            follow(box)
            wait(60)
            assertNull(box.current.value)
            assertEquals(ReadyMessage.NotSent, box.openReady())
            assertTrue(sms.sent.isEmpty())
            assertNull(box(session).current.value)

            isOnline = true
            wait(60)
            assertEquals(1, sent.size)
            assertTrue("\"Secret\"" in sent.single())
            assertEquals(null, asked.last())
            box.raise(AlertSource.Secret, place, "en")
            wait(20)
            assertEquals(2, sent.size)
        }

    @Test
    fun a_refused_secret_alert_shows_nothing_and_an_open_one_never_stops_the_button() =
        runTest {
            refusal = HttpStatusCode.BadRequest to "wrong_format"
            val box = box()
            box.raise(AlertSource.Secret, place, "en")
            box.raise(AlertSource.Button, place, "en")
            assertEquals(AlertSource.Button, box.current.value?.source)
            box.raise(AlertSource.Secret, place, "en")
            assertEquals(AlertSource.Button, box.current.value?.source)
            box.close()
            box.raise(AlertSource.Secret, place, "en")
            follow(box)
            wait(30)
            assertNull(box.current.value)
            assertEquals(null, asked.last())
        }

    @Test
    fun the_rider_learns_at_once_that_nobody_is_on_duty() =
        runComposeUiTest {
            isTeamThere = false
            signIn()
            open()
            onNodeWithText("Tell my contacts and the team").performScrollTo()
            press("Tell my contacts and the team")
            press("Send the alert")
            waitUntil { sent.isNotEmpty() }
            waitForIdle()
            onNodeWithText("Nobody from our team is on duty now.", substring = true).assertExists()
        }

    @Test
    fun a_cancelled_question_sends_nothing() =
        runComposeUiTest {
            signIn()
            open()
            onNodeWithText("Tell my contacts and the team").performScrollTo()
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
            onNodeWithText("Tell my contacts and the team").performScrollTo()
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
            onNodeWithText("Tell my contacts and the team").performScrollTo()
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

    @Test
    fun without_internet_the_phone_tells_each_contact_once_after_a_short_wait() =
        runTest {
            sms.right.value = SmsRight.Given
            sms.unreachable += "+8801900000000"
            val session = signIn()
            isOnline = false
            val box = box(session)
            box.raise(AlertSource.Crash, place, "en")
            follow(box)
            assertTrue(sms.sent.isEmpty())

            wait(10)
            assertEquals(listOf("+8801800000000" to "text of Crash"), sms.sent)
            isOnline = true
            wait(10)
            assertTrue(""""toldByPhone":["c1"]""" in sent.single())
            wait(60)
            assertEquals(1, sms.sent.size)
            assertEquals(1, sent.size)
        }

    @Test
    fun a_message_the_server_could_not_send_leaves_from_the_phone_and_the_server_hears_it() =
        runTest {
            sms.right.value = SmsRight.Given
            state = "Failed"
            val box = box()
            box.raise(AlertSource.Button, place, "en")
            follow(box)
            assertEquals(listOf("+8801800000000"), sms.sent.map { it.first })
            state = "ByPhone"
            wait(10)
            assertTrue(""""toldByPhone":["c1"]""" in sent.last())
            wait(60)
            assertEquals(2, sent.size)
            assertEquals(1, sms.sent.size)
        }

    @Test
    fun a_refused_alert_still_reaches_the_contacts_from_the_phone() =
        runTest {
            sms.right.value = SmsRight.Given
            refusal = HttpStatusCode.TooManyRequests to "alerts.too_many"
            val box = box()
            box.raise(AlertSource.Button, place, "en")
            follow(box)
            assertEquals(listOf("+8801800000000", "+8801900000000"), sms.sent.map { it.first })
            assertNull(asked.last())
        }

    @Test
    fun a_closed_alert_tells_nobody_else() =
        runTest {
            sms.right.value = SmsRight.Given
            val session = signIn()
            isOnline = false
            val box = box(session)
            box.raise(AlertSource.Button, place, "en")
            follow(box)
            box.close()
            wait(60)
            assertTrue(sms.sent.isEmpty())
        }

    @Test
    fun a_ready_message_counts_only_after_it_was_sent() =
        runTest {
            val box = box()
            assertEquals(ReadyMessage.NotSent, box.openReady())
            box.raise(AlertSource.Button, place, "en")
            assertEquals(ReadyMessage.Unknown, box.openReady())
            assertEquals(listOf("+8801800000000", "+8801900000000"), sms.opened.single().first)
            assertEquals(emptyList(), box.current.value?.toldByPhone)

            sms.answer = ReadyMessage.Sent
            box.openReady()
            assertEquals(listOf("c1", "c2"), box.current.value?.toldByPhone)
            assertEquals(ReadyMessage.NotSent, box.openReady())
            assertEquals(2, sms.opened.size)
        }

    @Test
    fun the_ready_message_is_opened_with_one_tap_and_confirmed_with_another() =
        runComposeUiTest {
            runTest { ContactBook(safe, signIn(), 1).refresh() }
            isOnline = false
            open()
            onNodeWithText("Tell my contacts and the team").performScrollTo()
            press("Tell my contacts and the team")
            press("Send the alert")
            onNodeWithText("Not told yet: Tuli.").assertExists()
            pressBelow("Open a ready message")
            assertTrue("Call me now" in sms.opened.single().second)
            onNodeWithText("has not been sent", substring = true).assertExists()
            pressBelow("I sent the message")
            onNodeWithText("Not told yet: Tuli.").assertDoesNotExist()
        }

    @Test
    fun a_phone_that_cannot_open_a_message_says_so() =
        runComposeUiTest {
            sms.answer = ReadyMessage.NotSent
            runTest { ContactBook(safe, signIn(), 1).refresh() }
            isOnline = false
            open()
            onNodeWithText("Tell my contacts and the team").performScrollTo()
            press("Tell my contacts and the team")
            press("Send the alert")
            pressBelow("Open a ready message")
            onNodeWithText("The message was not sent.", substring = true).assertExists()
        }

    @Test
    fun the_words_hold_the_place_the_time_and_the_map() =
        runTest {
            val words =
                AlertWords(
                    BuiltInFiles,
                    MutableStateFlow(builtInSettings()),
                ) { TimeZoneContext.System.get("Asia/Dhaka") }
            val alert = RaisedAlert("1", AlertSource.Button, time, "en", place)
            val text = words.write(alert)

            assertTrue("at 6:00 am" in text)
            assertTrue("On Invented Road" in text)
            assertTrue("query=23.75000,90.39000" in text)
            assertFalse("{" in text)
            assertTrue("23.75000, 90.39000" in words.write(alert.copy(place = place.copy(words = null))))
            val crash = words.write(alert.copy(source = AlertSource.Crash, place = null))
            assertTrue("may have crashed" in crash)
            assertTrue("Their place is not known." in crash)
        }

    private fun ComposeUiTest.pressBelow(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }
}
