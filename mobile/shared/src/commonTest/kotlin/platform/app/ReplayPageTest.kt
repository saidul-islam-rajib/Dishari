package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.coroutines.runBlocking
import kotlinx.io.files.Path
import platform.app.accident.ShareSheet
import platform.app.account.Session
import platform.app.collecting.RECORD_RIDES
import platform.app.files.tolerantJson
import platform.app.replaying.SavedRide
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals

@OptIn(ExperimentalTestApi::class)
class ReplayPageTest : ScreenTest() {
    private val asked = mutableListOf<String>()
    private val shared = mutableListOf<String>()
    private var right = RECORD_RIDES
    private var isOpened = true
    private var status = HttpStatusCode.OK
    private var firstRides = listOf("r1", "r2")
    private var points =
        tolerantJson.encodeToString(SavedRide.read(phoneSamples.getValue("replay-straight")).points)

    private val share =
        object : ShareSheet {
            override suspend fun open(
                title: String,
                text: String,
                files: List<Path>,
                type: String,
            ): Boolean {
                shared += files.single().name
                return isOpened
            }
        }

    private fun describe(ids: List<String>) =
        ids.joinToString(",") {
            """{ "id": "$it", "startedAt": "2026-12-20T06:00:00Z", "endedAt": "2026-12-20T06:42:00Z" }"""
        }

    private val answer: Answer = { request ->
        val path = request.url.encodedPath.removePrefix("/api/")
        asked += path + request.url.encodedQuery.let { if (it.isEmpty()) "" else "?$it" }

        when (path) {
            "accounts/connect/token" -> {
                json("""{ "access_token": "a", "refresh_token": "r" }""")
            }

            "accounts/account" -> {
                json("""{ "id": "a1", "number": "+8801700000000" }""")
            }

            "accounts/account/age" -> {
                json("""{ "stated": true, "needsGuardian": false }""")
            }

            "accounts/account/permissions" -> {
                json("""["$right"]""")
            }

            "evidence/finds" -> {
                json("[]")
            }

            "evidence/rides" -> {
                when {
                    status != HttpStatusCode.OK -> {
                        json("""{ "errors": [{ "code": "server.failed" }] }""", status)
                    }

                    "after" in request.url.encodedQuery -> {
                        json(
                            """{ "items": [${describe(listOf("r3"))}], "hasMore": false }""",
                        )
                    }

                    else -> {
                        json("""{ "items": [${describe(firstRides)}], "hasMore": ${firstRides.isNotEmpty()} }""")
                    }
                }
            }

            "evidence/rides/r1" -> {
                json("""{ "id": "r1", "startedAt": "2026-12-20T06:00:00Z", "points": $points, "bumps": [] }""")
            }

            else -> {
                json("{}")
            }
        }
    }

    private fun ComposeUiTest.start() {
        val safe = MemoryStorage()
        runBlocking { Session(safe, fakeServer(answer = answer)).signIn(emptyMap()) }
        setContent { App(fakeDevice(safeStorage = safe, answer = answer, share = share)) }
        waitUntil(timeoutMillis = 10_000) { "accounts/account/permissions" in asked }
        waitForIdle()
    }

    private fun ComposeUiTest.await(text: String) =
        waitUntil(timeoutMillis = 10_000) { onAllNodesWithText(text).fetchSemanticsNodes().isNotEmpty() }

    private fun ComposeUiTest.press(
        text: String,
        at: Int = 0,
    ) {
        await(text)
        onAllNodes(hasText(text) and hasClickAction())[at].performScrollTo().performClick()
        waitForIdle()
    }

    @Test
    fun a_filmed_ride_is_replayed_and_its_file_shared() =
        runComposeUiTest {
            start()
            press("Replay a ride")
            await("Minutes: 42")
            press("Show older rides")
            await("Minutes: 42")
            assertEquals("evidence/rides?after=r2", asked.last())
            assertEquals(3, onAllNodesWithText("Minutes: 42").fetchSemanticsNodes().size)
            onNodeWithText("Show older rides").assertDoesNotExist()

            press("Replay")
            await("No warning on this ride.")
            press("Share the replay file")
            assertEquals(listOf("replay.json"), shared)
            isOpened = false
            press("Share the replay file")
            await("No app on this phone can take the file. Install one that keeps files, then try again.")
            onNodeWithContentDescription("Back").performScrollTo().performClick()
            waitForIdle()
            onNodeWithContentDescription("Back").performScrollTo().performClick()
            waitForIdle()
            await("Replay a ride")
        }

    @Test
    fun a_damaged_ride_says_so_and_the_list_stays() =
        runComposeUiTest {
            points = "[]"
            start()
            press("Replay a ride")
            press("Replay")
            await("This ride is damaged and can't be replayed.")
            await("Minutes: 42")
        }

    @Test
    fun without_rides_or_without_an_answer_the_page_says_what_to_do() =
        runComposeUiTest {
            firstRides = emptyList()
            status = HttpStatusCode.ServiceUnavailable
            start()
            press("Replay a ride")
            await("Try again")
            status = HttpStatusCode.OK
            press("Try again")
            await("You have not sent a filmed ride yet.")
        }

    @Test
    fun people_who_do_not_film_have_no_replay() =
        runComposeUiTest {
            right = "holes.visit"
            start()
            onNodeWithText("Replay a ride").assertDoesNotExist()
        }
}
