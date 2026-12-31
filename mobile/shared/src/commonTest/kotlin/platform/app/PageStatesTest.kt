package platform.app

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.respond
import io.ktor.http.HttpStatusCode
import io.ktor.http.headersOf
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.test.runTest
import platform.app.connection.Network
import platform.app.connection.NetworkWatch
import platform.app.connection.Problem
import platform.app.connection.ServerRefusal
import platform.app.files.BuiltInFiles
import platform.app.shared.FirstLook
import platform.app.shared.ListLook
import platform.app.shared.LocalPageHelp
import platform.app.shared.PageHelp
import platform.app.shared.WaitingTimes
import platform.app.shared.Work
import platform.app.shared.readWaitingTimes
import platform.app.shared.rememberWork
import platform.app.storage.MemoryStorage
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.readTexts
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertTrue

private const val PAUSED = """{ "errors": [{ "code": "request.paused" }] }"""

private class SwitchedNetwork(
    first: Network,
) : NetworkWatch {
    override val state = MutableStateFlow(first)
}

@OptIn(ExperimentalTestApi::class)
class PageStatesTest : ScreenTest() {
    private var isAnswering by mutableStateOf(false)
    private var refusal: ServerRefusal? = null
    private var tries = 0

    private fun ComposeUiTest.show(
        help: PageHelp = PageHelp(),
        content: @Composable (Work, () -> Unit) -> Unit = { work, again -> FirstLook(work, again) },
    ) = showDesigned {
        val texts by produceState<Texts?>(null) { value = BuiltInFiles.readTexts("en") }
        val work = rememberWork()
        val look: suspend () -> Unit = {
            tries++
            refusal?.let { throw it }
            if (!isAnswering) awaitCancellation()
        }
        LaunchedEffect(Unit) { work.run(look) }
        texts?.let {
            CompositionLocalProvider(LocalTexts provides it, LocalPageHelp provides help) {
                Column(Modifier.verticalScroll(rememberScrollState())) { content(work) { work.start(look) } }
            }
        }
    }

    private fun refuse(
        status: Int,
        code: String,
    ) {
        refusal = ServerRefusal(status, listOf(Problem(code)))
    }

    private fun ComposeUiTest.again() =
        onNode(hasText("Try again") and hasClickAction()).performScrollTo().performClick()

    @Test
    fun a_page_that_waits_long_says_that_it_is_slow() =
        runComposeUiTest {
            show(PageHelp(WaitingTimes(0.3, 5.0)))
            waitForIdle()
            onNodeWithText("Loading").assertIsDisplayed()

            mainClock.advanceTimeBy(5_100)
            onNodeWithText("Your internet is slow. We keep trying.").assertIsDisplayed()
            onNodeWithText("Loading").assertDoesNotExist()
        }

    private fun explains(
        status: Int,
        code: String,
        title: String,
        help: String,
        page: PageHelp = PageHelp(),
    ) = runComposeUiTest {
        refuse(status, code)
        show(page)
        waitForIdle()
        onNodeWithText(title).assertIsDisplayed()
        onNodeWithText(help, substring = true).assertExists()

        again()
        waitForIdle()
        assertEquals(2, tries)
    }

    @Test
    fun no_internet_says_what_still_works() =
        explains(0, Problem.NO_CONNECTION, "No internet", "Road warnings and SOS still work")

    @Test
    fun a_fault_on_our_side_never_blames_the_phone() =
        explains(500, Problem.UNEXPECTED, "Something went wrong on our side", "It isn't your phone")

    @Test
    fun a_service_that_is_off_is_our_side() =
        explains(503, "request.service_off", "Something went wrong on our side", "It isn't your phone")

    @Test
    fun a_removed_page_says_so() = explains(404, "request.unknown", "This page isn't available", "the link is old")

    @Test
    fun a_closed_page_says_so() =
        explains(403, "request.not_allowed", "You can't open this page", "Your account doesn't include it")

    @Test
    fun a_page_after_the_sign_in_ended_says_so() =
        explains(401, "sessions.ended", "Please sign in again", "You are signed out")

    @Test
    fun an_unknown_code_is_never_shown() =
        explains(404, "nobody.knows", "This page isn't available", "Something went wrong")

    @Test
    fun a_pause_shows_when_it_ends() =
        explains(
            503,
            ServerRefusal.PAUSED,
            "We are working on the app",
            "It should be back at 6:30 am",
            PageHelp(pauseEnds = "6:30 am"),
        )

    @Test
    fun a_pause_without_an_end_promises_nothing() =
        runComposeUiTest {
            refuse(503, ServerRefusal.PAUSED)
            show()
            waitForIdle()
            onNodeWithText("It should be back", substring = true).assertDoesNotExist()
        }

    @Test
    fun an_old_app_leads_to_the_store_only_if_there_is_one() =
        runComposeUiTest {
            refuse(426, ServerRefusal.TOO_OLD)
            show(PageHelp(store = "https://store.example"))
            waitForIdle()
            onNodeWithText("Please update the app").assertIsDisplayed()
            onNode(hasText("Update") and hasClickAction()).assertExists()
        }

    @Test
    fun the_page_loads_by_itself_when_the_internet_is_back() =
        runComposeUiTest {
            val network = SwitchedNetwork(Network.None)
            refuse(0, Problem.NO_CONNECTION)
            show(PageHelp(network = network))
            waitForIdle()
            assertEquals(1, tries)

            network.state.value = Network.Paid
            waitForIdle()
            assertEquals(2, tries)
            waitForIdle()
            assertEquals(2, tries)
        }

    @Test
    fun an_empty_list_is_not_the_same_as_a_list_that_did_not_load() =
        runComposeUiTest {
            var isEmpty by mutableStateOf(true)
            refuse(0, Problem.NO_CONNECTION)
            show { work, again -> ListLook(work, isEmpty, "Nothing here yet", again) }
            waitForIdle()
            onNodeWithText("No internet").assertIsDisplayed()
            onNodeWithText("Nothing here yet").assertDoesNotExist()

            isEmpty = false
            waitForIdle()
            onNodeWithText("No internet").assertDoesNotExist()
            onNodeWithText("There is no internet right now", substring = true).assertExists()

            isEmpty = true
            refusal = null
            isAnswering = true
            again()
            waitForIdle()
            onNodeWithText("Nothing here yet").assertIsDisplayed()
        }

    @Test
    fun the_times_come_from_the_shared_file() =
        runTest {
            val times = BuiltInFiles.readWaitingTimes()
            assertTrue(times.shapesAfterSeconds < times.slowSeconds)
        }

    @Test
    fun the_phone_knows_about_a_pause_from_every_answer() =
        runTest {
            var isPaused = true
            val server =
                fakeServer {
                    when {
                        !isPaused -> respond("{}")

                        it.url.encodedPath.endsWith(
                            "hole-map",
                        ) -> respond("{}", headers = headersOf("App-Paused", "True"))

                        else -> respond(PAUSED, HttpStatusCode.ServiceUnavailable, headersOf("App-Paused", "True"))
                    }
                }
            assertFailsWith<ServerRefusal> { server.send("payments", "receipts") }
            assertTrue(server.isPaused.value)
            server.send("live", "hole-map")
            assertTrue(server.isPaused.value)

            isPaused = false
            server.send("live", "hole-map")
            assertFalse(server.isPaused.value)
        }

    @Test
    fun a_pause_is_shown_on_top_and_the_emergency_button_stays() =
        runComposeUiTest {
            val storage = MemoryStorage()
            storage.write("settings", """{ "values": { "apps.pause_ends": "6:30 am" } }""")
            setContent {
                App(
                    fakeDevice(storage) {
                        respond(PAUSED, HttpStatusCode.ServiceUnavailable, headersOf("App-Paused", "True"))
                    },
                )
            }
            waitForIdle()
            onNodeWithText("It should be back at 6:30 am", substring = true).assertExists()
            onNodeWithText("SOS").assertIsDisplayed()
        }
}
