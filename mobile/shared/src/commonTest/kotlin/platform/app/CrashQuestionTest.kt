package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.http.encodedPath
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.Job
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.currentTime
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.account.Session
import platform.app.emergency.CrashAlarm
import platform.app.emergency.CrashQuestion
import platform.app.emergency.CrashStep
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

@OptIn(ExperimentalTestApi::class, ExperimentalCoroutinesApi::class)
class CrashQuestionTest : ScreenTest() {
    private val storage = MemoryStorage()
    private val safe = MemoryStorage()
    private val crash = MutableStateFlow<Duration?>(null)
    private val sent = mutableListOf<String>()
    private var time = Instant.parse("2027-01-01T00:00:00Z")
    private var sounds = 0
    private var rests = 0
    private var raised = 0
    private var readTexts: suspend () -> Unit = {}

    private val answer: Answer = { request ->
        val path = request.url.encodedPath.removePrefix("/api/")
        if (path.startsWith("support/alerts")) sent += path

        when (path) {
            "accounts/connect/token" -> json("""{ "access_token": "a", "refresh_token": "r" }""")
            "support/alerts" -> json("""{ "id": "x", "messages": [] }""")
            else -> json("{}")
        }
    }

    private fun TestScope.question(kept: Storage = storage) =
        CrashQuestion(
            storage = kept,
            crash = crash,
            clear = { crash.value = null },
            settings = MutableStateFlow(builtInSettings()),
            elapsed = { currentTime.milliseconds },
            alarm = CrashAlarm({ sounds++ }, { rests++ }),
            now = { time },
        ) {
            readTexts()
            raised++
        }

    private fun TestScope.start(question: CrashQuestion): Job =
        backgroundScope.launch { question.run() }.also { runCurrent() }

    private fun TestScope.crash() {
        crash.value = 1.seconds
        runCurrent()
    }

    private fun TestScope.wait(duration: Duration) {
        time += duration
        advanceTimeBy(duration)
        runCurrent()
    }

    @Test
    fun no_answer_raises_the_alert_once() =
        runTest {
            val question = question()
            start(question)
            crash()
            assertEquals(CrashStep.Asking(30), question.step.value)
            wait(10.seconds)
            assertEquals(CrashStep.Asking(20), question.step.value)
            assertEquals(3, sounds)
            assertEquals(0, raised)
            wait(20.seconds)
            assertEquals(CrashStep.Unanswered, question.step.value)
            wait(10.minutes)
            assertEquals(1, raised)
            assertEquals(6, sounds)
            assertEquals(1, rests)
            question.answer()
            assertNull(question.step.value)
        }

    @Test
    fun an_answer_at_the_last_second_stops_it() =
        runTest {
            val question = question()
            start(question)
            crash()
            wait(29_999.milliseconds)
            assertEquals(CrashStep.Asking(1), question.step.value)
            question.answer()
            wait(5.minutes)
            assertNull(question.step.value)
            assertEquals(0, raised)
            assertEquals(1, rests)
        }

    @Test
    fun an_answer_while_the_alert_is_being_written_still_stops_it() =
        runTest {
            readTexts = { awaitCancellation() }
            val question = question()
            start(question)
            crash()
            wait(30.seconds)
            question.answer()
            wait(1.minutes)
            assertEquals(0, raised)
            assertNull(question.step.value)
        }

    @Test
    fun a_rider_who_asks_for_help_does_not_wait() =
        runTest {
            val question = question()
            question.askForHelp()
            start(question)
            assertNull(question.step.value)
            crash()
            question.askForHelp()
            runCurrent()
            assertEquals(1, raised)
            assertEquals(CrashStep.Unanswered, question.step.value)
        }

    @Test
    fun a_second_crash_is_asked_again() =
        runTest {
            val question = question()
            start(question)
            crash()
            question.answer()
            crash()
            assertEquals(CrashStep.Asking(30), question.step.value)
            wait(30.seconds)
            crash()
            assertEquals(CrashStep.Asking(30), question.step.value)
        }

    @Test
    fun a_closed_screen_goes_on_with_the_same_countdown() =
        runTest {
            val question = question()
            val screen = start(question)
            crash()
            wait(10.seconds)
            screen.cancel()
            runCurrent()
            wait(5.seconds)
            start(question)
            assertEquals(CrashStep.Asking(15), question.step.value)
            wait(15.seconds)
            assertEquals(1, raised)
        }

    @Test
    fun a_closed_app_asks_again_from_the_start_unless_it_is_long_ago() =
        runTest {
            val first = start(question())
            crash()
            wait(20.seconds)
            first.cancel()
            runCurrent()

            time += 29.minutes
            val next = question()
            start(next)
            assertEquals(CrashStep.Asking(30), next.step.value)
            assertEquals(0, raised)

            time += 2.minutes
            val late = question()
            start(late)
            assertNull(late.step.value)
            assertNull(storage.read("crash-question"))
        }

    @Test
    fun a_full_phone_still_asks() =
        runTest {
            val full =
                object : Storage {
                    override fun read(name: String): String? = null

                    override fun write(
                        name: String,
                        value: String?,
                    ): Unit = throw IOException("full")
                }
            start(question(full))
            crash()
            wait(30.seconds)
            assertEquals(1, raised)
        }

    private fun ComposeUiTest.open() {
        storage.write("crash-question", "\"${Clock.System.now()}\"")
        setContent { App(fakeDevice(storage = storage, safeStorage = safe, answer = answer)) }
        waitForIdle()
        onNodeWithText("Are you okay?").assertExists()
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performClick()
        waitForIdle()
    }

    @Test
    fun one_tap_on_the_screen_stops_it() =
        runComposeUiTest {
            open()
            onNodeWithText("You aren't signed in", substring = true).assertExists()
            press("I'm okay")
            onNodeWithText("Are you okay?").assertDoesNotExist()
            assertNull(storage.read("crash-question"))
            assertTrue(sent.isEmpty())
        }

    @Test
    fun help_opens_the_emergency_page_and_sends_the_alert() =
        runComposeUiTest {
            runBlocking { Session(safe, fakeServer(answer = answer)).signIn(emptyMap()) }
            open()
            onNodeWithText("we tell our team", substring = true).assertExists()
            press("Get help now")
            waitUntil { sent.isNotEmpty() }
            onNodeWithText("Your alert arrived.", substring = true).assertExists()
            assertEquals(listOf("support/alerts"), sent)
        }
}
