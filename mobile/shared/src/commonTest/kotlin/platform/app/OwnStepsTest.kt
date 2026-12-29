package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.http.encodedPath
import kotlinx.coroutines.runBlocking
import platform.app.account.OwnStep
import platform.app.account.Session
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Instant

@OptIn(ExperimentalTestApi::class)
class OwnStepsTest : ScreenTest() {
    private var steps = "[]"
    private val now = Instant.parse("2026-12-01T06:00:00Z")

    private val answer: Answer = { request ->
        when (request.url.encodedPath.removePrefix("/api/")) {
            "accounts/connect/token" -> json("""{ "access_token": "a", "refresh_token": "r" }""")
            "accounts/account" -> json("""{ "id": "a1", "name": "Salma" }""")
            "accounts/account/age" -> json("""{ "stated": true }""")
            "accounts/account/children" -> json("[]")
            "evidence/misuse" -> json(steps)
            else -> json("{}")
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

    @Test
    fun a_step_shows_its_reason_and_that_warnings_go_on() =
        runComposeUiTest {
            steps = """[{ "id": "s1", "kind": "Suspension", "scope": "Uploads", "reason": "Blurry pictures",
                "endsAt": "2020-01-01T00:00:00Z" }, { "id": "s2", "kind": "Future", "scope": "Everything", "reason": "New" }]"""
            open()
            onNodeWithText("Your pictures and videos are stopped for a time").assertExists()
            onNodeWithText("Reason: Blurry pictures").assertExists()
            onNodeWithText("It ends by itself in 1 hours or less.").assertExists()
            onNodeWithText("Reason: New").assertExists()
        }

    @Test
    fun without_steps_nothing_is_shown() =
        runComposeUiTest {
            open()
            onNodeWithText("Salma").assertExists()
            onNodeWithText("Reason", substring = true).assertDoesNotExist()
        }

    @Test
    fun the_hours_left_are_rounded_up() {
        val step = OwnStep("s", "Suspension", "Everything", "r", now + 61.minutes)
        assertEquals(2, step.hoursLeft(now))
        assertEquals(1, step.hoursLeft(now + 1.minutes))
        assertNull(step.copy(endsAt = null).hoursLeft(now))
    }
}
