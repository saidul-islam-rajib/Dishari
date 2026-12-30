package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpMethod
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.datetime.TimeZoneContext
import kotlinx.io.IOException
import platform.app.account.Session
import platform.app.connection.ServerRefusal
import platform.app.emergency.AlertSource
import platform.app.files.BuiltInFiles
import platform.app.reporting.NoLaterSending
import platform.app.reporting.SendRun
import platform.app.storage.MemoryStorage
import platform.app.support.TalkBox
import platform.app.support.TalkKind
import platform.app.support.TalkState
import platform.app.texts.clockOfHour
import platform.app.texts.moment
import platform.app.texts.readTexts
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Instant

@OptIn(ExperimentalTestApi::class, ExperimentalCoroutinesApi::class)
class HelpTest : ScreenTest() {
    private val sent = mutableListOf<Pair<String, String>>()
    private val safe = MemoryStorage()
    private val storage = MemoryStorage()
    private var isOnline = true
    private var problem: String? = null
    private var status = HttpStatusCode.Conflict
    private var account = "a1"
    private var number = """"number": "+8801700000000","""
    private var listed = emptyList<String>()
    private var real = "[]"

    private fun describe(
        id: String = "t1",
        state: String = "Open",
        messages: String = """{ "id": "m1", "text": "The map is wrong.", "at": "2027-01-01T04:00:00Z" }""",
        extra: String = "",
        kind: String = "App",
    ) = """{ "ticket": { "id": "$id", "number": 1001, "kind": "$kind", "state": "$state", $extra
        "openedAt": "2027-01-01T04:00:00Z", "changedAt": "2027-01-01T04:00:00Z" }, "messages": [$messages] }"""

    private val answer: Answer = answer@{ request ->
        val path = request.url.encodedPath.removePrefix("/api/")
        if (!isOnline) throw IOException("no internet")

        if (path.startsWith("support/tickets") && request.method != HttpMethod.Get) {
            val body = request.body.toByteArray().decodeToString()
            sent += path to body
            problem?.let { return@answer json("""{ "errors": [{ "code": "$it" }] }""", status) }
            val id = Regex(""""id":"([^"]+)"""").find(body)!!.groupValues[1]
            val changed =
                describe(
                    id,
                    if (path.endsWith("/close")) "Closed" else "Open",
                    kind =
                        if ("Fake" in
                            body
                        ) {
                            "Fake"
                        } else {
                            "App"
                        },
                )
            listed = listOf(changed)
            return@answer json(changed)
        }

        when (path) {
            "accounts/connect/token" -> json("""{ "access_token": "a", "refresh_token": "r" }""")
            "accounts/account" -> json("""{ "id": "$account", $number "name": "Salma" }""")
            "accounts/account/age" -> json("""{ "stated": true }""")
            "accounts/account/children", "accounts/account/permissions" -> json("[]")
            "support/contacts", "support/numbers" -> json("[]")
            "support/alerts" -> json("""{ "messages": [] }""")
            "accounts/account/messages" -> json(real)
            "support/tickets" -> json(listed.joinToString(prefix = "[", postfix = "]"))
            else -> json("{}")
        }
    }

    private fun signIn(): Session {
        val session = Session(safe, fakeServer(answer = answer))
        runBlocking {
            session.signIn(emptyMap())
            session.readAccount()
        }
        return session
    }

    private fun ComposeUiTest.open() {
        setContent { App(fakeDevice(storage, safe, answer = answer)) }
        waitForIdle()
        onNode(hasText("Help") and hasClickAction()).performClick()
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

    private fun TestScope.box(session: Session): TalkBox {
        val box = TalkBox(safe, session, NoLaterSending, 10)
        backgroundScope.launch { box.keepSent() }
        runCurrent()
        return box
    }

    @Test
    fun without_an_account_the_emergency_call_comes_first() =
        runComposeUiTest {
            open()
            onNodeWithText("The team answers every day from 9:00 am to 9:00 pm.").assertExists()
            onNodeWithText("Write to the team").assertDoesNotExist()
            press("Open my account")
            onNode(hasText("Account") and hasClickAction()).assertIsSelected()
            onNode(hasText("Help") and hasClickAction()).performClick()
            waitForIdle()
            press("I am hurt")
            onNodeWithText("Call 999").assertExists()
        }

    @Test
    fun real_messages_are_listed_and_a_fake_is_reported_once() =
        runComposeUiTest {
            real =
                """[{ "id": "m1", "kind": "Code", "channel": "WhatsApp", "sentAt": "2027-01-01T04:00:00Z" }]"""
            signIn()
            open()
            press("Is this message real?")
            onNodeWithText(
                "Our team never asks for your code or PIN. Whoever asks for it is not from us.",
            ).assertExists()
            onNodeWithText("A code to confirm your number or email").assertExists()
            val texts = runBlocking { BuiltInFiles.readTexts("en") }
            onNodeWithText("WhatsApp, ${texts.moment(Instant.parse("2027-01-01T04:00:00Z"))}").assertExists()

            press("Report a fake")
            assertTrue(""""kind":"Fake"""" in sent.single().second)
            onNodeWithText("Fake message or call").assertExists()
            onNodeWithContentDescription("Back").performClick()
            waitForIdle()
            press("Is this message real?")
            press("Report a fake")
            assertEquals(1, sent.size)
            onNodeWithText("Fake message or call").assertExists()
        }

    @Test
    fun without_a_message_the_list_says_so() =
        runComposeUiTest {
            signIn()
            open()
            press("Is this message real?")
            onNodeWithText("We haven't sent you any message lately.").assertExists()
        }

    @Test
    fun without_an_account_the_warning_about_codes_still_shows() =
        runComposeUiTest {
            open()
            press("Is this message real?")
            onNodeWithText(
                "Our team never asks for your code or PIN. Whoever asks for it is not from us.",
            ).assertExists()
            onNodeWithText("Report a fake").assertDoesNotExist()
            press("Open my account")
            onNode(hasText("Account") and hasClickAction()).assertIsSelected()
        }

    @Test
    fun a_question_reaches_the_team_and_the_answer_comes_back() =
        runComposeUiTest {
            signIn()
            open()
            onNodeWithText("You haven't asked anything yet.").assertExists()
            press("Write to the team")
            onNodeWithText("Send to the team").performScrollTo().assertIsNotEnabled()
            press("Hole or warning")
            type("Your message", " The map is wrong. ")
            press("Call me back")
            press("Send to the team")

            assertEquals("support/tickets", sent.single().first)
            assertTrue(
                """"kind":"Danger","text":"The map is wrong.","wantsCall":true""" in sent.single().second,
            )
            val id = Regex(""""id":"([^"]+)"""").find(sent.single().second)!!.groupValues[1]
            listed =
                listOf(
                    describe(
                        id,
                        "Answered",
                        """{ "id": "m2", "text": "It is fixed.", "at": "2027-01-01T05:00:00Z",
                            "isFromTeam": true, "name": "Mina" }""",
                        """"inCharge": "Mina",""",
                    ),
                )
            mainClock.advanceTimeBy(21_000)
            waitForIdle()
            onNodeWithText("Answered").assertExists()
            press("The app")
            onNodeWithText("Mina").assertExists()
            onNodeWithText("It is fixed.").assertExists()
            onNodeWithText("Mina takes care of this.").assertExists()
            onNodeWithText("No. 1001").assertExists()

            type("Write more", "Thank you")
            press("Send to the team")
            assertTrue("\"text\":\"Thank you\"" in sent.last().second)
            assertEquals("support/tickets/write", sent.last().first)
            press("This is solved")
            assertEquals("support/tickets/close" to """{"id":"$id"}""", sent.last())
            onNodeWithText("Closed").assertExists()
            onNodeWithText("This is solved").assertDoesNotExist()
        }

    @Test
    fun somebody_hurt_sees_the_call_before_the_form() =
        runComposeUiTest {
            number = ""
            signIn()
            open()
            press("Write to the team")
            onNodeWithText("Are you hurt", substring = true).assertDoesNotExist()
            press("I am hurt")
            onNodeWithText("Are you hurt", substring = true).assertExists()
            onNodeWithText("Confirm a phone number in your account first.").assertExists()
            type("Your message", "My leg")
            press("Send to the team")
            assertTrue(""""kind":"Hurt","text":"My leg","wantsCall":false""" in sent.single().second)
        }

    @Test
    fun a_closed_talk_that_is_too_old_takes_no_more_words() =
        runComposeUiTest {
            listed = listOf(describe(state = "Closed", extra = """"canGoOn": false,"""))
            signIn()
            open()
            press("The app")
            onNodeWithText("This question was closed long ago. Please write a new one.").assertExists()
            onNodeWithText("Write more").assertDoesNotExist()
            onNodeWithContentDescription("Back").performClick()
            onNodeWithText("Your questions").assertExists()
        }

    @Test
    fun a_question_without_internet_is_kept_and_shown() =
        runComposeUiTest {
            signIn()
            isOnline = false
            open()
            press("Write to the team")
            type("Your message", "First line\nsecond line")
            press("Send to the team")
            onNodeWithText("First line").assertExists()
            press("The app")
            onNodeWithText("It is saved on this phone", substring = true).assertExists()
            assertTrue(sent.isEmpty())
        }

    @Test
    fun a_refused_question_is_explained_and_can_be_sent_again_or_deleted() =
        runComposeUiTest {
            signIn()
            problem = "tickets.too_many"
            status = HttpStatusCode.TooManyRequests
            open()
            press("Write to the team")
            type("Your message", "Hello")
            press("Send to the team")
            onNodeWithText("Not accepted").assertExists()
            press("The app")
            onNodeWithText("You sent the most questions for one day.", substring = true).assertExists()
            press("Try again")
            assertEquals(2, sent.size)
            press("Delete")
            onNodeWithText("You haven't asked anything yet.").assertExists()
        }

    @Test
    fun words_wait_for_the_internet_in_their_order_and_go_once() =
        runTest {
            isOnline = true
            val session = signIn()
            isOnline = false
            val first = TalkBox(safe, session, NoLaterSending, 10)
            first.ask(TalkKind.App, "One", wantsCall = false)
            val id =
                first.waiting.value
                    .single()
                    .talkId
            first.write(id, "Two")

            val box = box(session)
            assertEquals(2, box.waiting.value.size)
            assertTrue(box.sending.first().isResting)
            assertFalse(box.sending.first().isDone)
            isOnline = true
            advanceTimeBy(11_000)
            runCurrent()

            assertEquals(listOf("support/tickets", "support/tickets/write"), sent.map { it.first })
            assertTrue(box.waiting.value.isEmpty())
            assertTrue(box.sending.first().isDone)
            assertEquals(
                id,
                box.talks.value
                    .single()
                    .ticket.id,
            )
        }

    @Test
    fun a_lost_answer_sends_the_same_ids_again() =
        runTest {
            val session = signIn()
            problem = "request.unexpected"
            status = HttpStatusCode.InternalServerError
            val box = box(session)
            box.ask(TalkKind.Other, "One", wantsCall = false)
            runCurrent()
            problem = null
            advanceTimeBy(11_000)
            runCurrent()
            assertEquals(2, sent.size)
            assertEquals(sent[0], sent[1])
        }

    @Test
    fun one_refused_talk_does_not_stop_another() =
        runTest {
            val session = signIn()
            val box = box(session)
            problem = "tickets.closed"
            box.write("old", "One")
            runCurrent()
            problem = null
            box.write("new", "Two")
            runCurrent()
            assertEquals(
                "old",
                box.waiting.value
                    .single()
                    .talkId,
            )
            assertTrue(box.sending.first().isDone)
        }

    @Test
    fun words_of_another_person_are_never_sent() =
        runTest {
            val session = signIn()
            isOnline = false
            TalkBox(safe, session, NoLaterSending, 10).ask(TalkKind.Other, "Private", wantsCall = false)
            isOnline = true
            account = "a2"
            val box = box(signIn())
            assertTrue(sent.isEmpty())
            assertTrue(box.waiting.value.isEmpty())
        }

    @Test
    fun talks_are_known_without_internet_and_leave_with_the_account() =
        runTest {
            listed = listOf(describe())
            val session = signIn()
            TalkBox(safe, session, NoLaterSending, 10).look()
            isOnline = false
            val box = TalkBox(safe, session, NoLaterSending, 10)
            assertFailsWith<ServerRefusal> { box.look() }
            assertEquals(
                TalkState.Open,
                box.talks.value
                    .single()
                    .ticket.state,
            )
            isOnline = true
            session.signOut()
            backgroundScope.launch { box.keepFresh() }
            runCurrent()
            assertTrue(box.talks.value.isEmpty())
        }

    @Test
    fun a_run_with_the_app_closed_sends_words_and_an_alert_or_asks_for_another() =
        runTest(StandardTestDispatcher()) {
            signIn()
            isOnline = false
            val device = fakeDevice(storage, safe, answer = answer)
            val parts = device.open()
            parts.alerts.raise(AlertSource.Button, null, "en")
            parts.talks.ask(TalkKind.Safety, "Hello", wantsCall = false)
            val ends = mutableListOf<Boolean>()
            val run = SendRun(backgroundScope) { parts }

            run.start { ends += it }
            runCurrent()
            assertEquals(listOf(false), ends)
            assertTrue(sent.isEmpty())

            isOnline = true
            run.start { ends += it }
            runCurrent()
            assertEquals(listOf(false, true), ends)
            assertEquals("support/tickets", sent.single().first)
            assertTrue(
                parts.alerts.current.value!!
                    .isReceived,
            )
        }

    @Test
    fun moments_are_written_in_the_time_of_the_phone() {
        val texts = runBlocking { BuiltInFiles.readTexts("en") }
        assertEquals(
            "2 January, 3:05 am",
            texts.moment(Instant.parse("2027-01-01T21:05:00Z"), TimeZoneContext.System.get("Asia/Dhaka")),
        )
        assertEquals(
            listOf("12:00 am", "9:00 am", "12:00 pm", "9:00 pm", "12:00 am"),
            listOf(0, 9, 12, 21, 24).map(texts::clockOfHour),
        )
    }
}
