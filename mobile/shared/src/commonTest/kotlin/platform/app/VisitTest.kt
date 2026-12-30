package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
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
import kotlinx.coroutines.runBlocking
import kotlinx.io.IOException
import platform.app.account.Session
import platform.app.files.BuiltInFiles
import platform.app.storage.MemoryStorage
import platform.app.texts.clock
import platform.app.texts.moment
import platform.app.texts.readTexts
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.time.Instant

private const val FIRST = "2027-02-14T04:00:00Z"
private const val SECOND = "2027-02-14T04:30:00Z"

@OptIn(ExperimentalTestApi::class)
class VisitTest : ScreenTest() {
    private val sent = mutableListOf<Pair<String, String>>()
    private val asked = mutableListOf<String>()
    private val safe = MemoryStorage()
    private val storage = MemoryStorage()
    private val texts = runBlocking { BuiltInFiles.readTexts("en") }
    private var isOnline = true
    private var problem: String? = null
    private var offices = listOf("o1" to "Invented office")
    private var times = listOf(FIRST, SECOND)
    private var listed = emptyList<String>()

    private fun describe(
        id: String = "v1",
        startsAt: String = FIRST,
        state: String = "Booked",
        extra: String = "",
    ) = """{ "id": "$id", "number": 101, "office": "Invented office", "address": "1 Invented Road",
        "officeId": "o1", "startsAt": "$startsAt", $extra "state": "$state", "canChange": ${state == "Booked"} }"""

    private val answer: Answer = answer@{ request ->
        val path = request.url.encodedPath.removePrefix("/api/")
        if (!isOnline) throw IOException("no internet")

        if (path.startsWith("support/office-visits") && request.method != HttpMethod.Get) {
            val body = request.body.toByteArray().decodeToString()
            sent += path to body
            problem?.let { return@answer json("""{ "errors": [{ "code": "$it" }] }""", HttpStatusCode.Conflict) }
            val id = Regex(""""id":"([^"]+)"""").find(body)!!.groupValues[1]
            val startsAt = Regex(""""startsAt":"([^"]+)"""").find(body)?.groupValues?.get(1) ?: FIRST
            val changed = describe(id, startsAt, if (path.endsWith("/cancel")) "Cancelled" else "Booked")
            listed = listOf(changed)
            return@answer json(changed)
        }

        when {
            path == "accounts/connect/token" -> {
                json("""{ "access_token": "a", "refresh_token": "r" }""")
            }

            path == "accounts/account" -> {
                json("""{ "id": "a1", "number": "+8801700000000", "name": "Salma" }""")
            }

            path == "accounts/account/age" -> {
                json("""{ "stated": true }""")
            }

            path == "support/offices" -> {
                json(
                    offices.joinToString(prefix = "[", postfix = "]") { (id, name) ->
                        """{ "id": "$id", "name": "$name", "address": "1 Invented Road", "hours": [] }"""
                    },
                )
            }

            path.endsWith("/times") -> {
                asked += "$path?${request.url.encodedQuery}"
                json(times.joinToString(prefix = "[", postfix = "]") { "\"$it\"" })
            }

            path == "support/office-visits" -> {
                json(listed.joinToString(prefix = "[", postfix = "]"))
            }

            path == "support/alerts" -> {
                json("""{ "messages": [] }""")
            }

            path.startsWith("support/") || path.startsWith("accounts/account/") -> {
                json("[]")
            }

            else -> {
                json("{}")
            }
        }
    }

    private fun ComposeUiTest.openVisits() {
        val session = Session(safe, fakeServer(answer = answer))
        runBlocking {
            session.signIn(emptyMap())
            session.readAccount()
        }
        setContent { App(fakeDevice(storage, safe, answer = answer)) }
        waitForIdle()
        press("Help")
        press("Visit the office")
    }

    private fun ComposeUiTest.press(text: String) {
        val node = onNode(hasText(text) and hasClickAction())
        if (text != "Help") node.performScrollTo()
        node.performClick()
        waitForIdle()
    }

    private fun clock(at: String) = texts.clock(Instant.parse(at))

    private fun moment(at: String) = texts.moment(Instant.parse(at))

    @Test
    fun a_time_is_booked_and_shown_with_its_number() =
        runComposeUiTest {
            openVisits()
            press("Book a visit")
            onNodeWithText("Choose a time first").performScrollTo().assertIsNotEnabled()
            onNodeWithText("What is it about? (optional)").performScrollTo().performTextInput(" My papers ")
            press(clock(SECOND))
            press("Book ${moment(SECOND)}")

            val (path, body) = sent.single()
            assertEquals("support/office-visits", path)
            assertTrue(""""officeId":"o1","startsAt":"$SECOND","about":"My papers"""" in body, body)
            onNodeWithText("Booked").assertExists()
            onNodeWithText("Visit number 101").assertExists()
            onNodeWithText(moment(SECOND)).assertExists()
            onNodeWithText("Book a visit").assertDoesNotExist()
        }

    @Test
    fun a_time_taken_by_somebody_else_makes_way_for_the_free_ones() =
        runComposeUiTest {
            openVisits()
            press("Book a visit")
            press(clock(FIRST))
            problem = "offices.time_taken"
            times = listOf(SECOND)
            press("Book ${moment(FIRST)}")
            onNodeWithText("This time is not free. Choose another one.").assertExists()
            onNodeWithText(clock(FIRST)).assertDoesNotExist()

            problem = null
            press(clock(SECOND))
            press("Book ${moment(SECOND)}")
            onNodeWithText("Booked").assertExists()
            val ids = sent.map { Regex(""""id":"([^"]+)"""").find(it.second)!!.groupValues[1] }
            assertEquals(1, ids.distinct().size)
        }

    @Test
    fun a_visit_is_moved_and_cancelled() =
        runComposeUiTest {
            listed = listOf(describe())
            openVisits()
            press("Change the time")
            assertEquals("support/offices/o1/times?except=v1", asked.last())
            press(clock(SECOND))
            press("Change to ${moment(SECOND)}")
            assertEquals("support/office-visits/move", sent.last().first)
            onNodeWithText(moment(SECOND)).assertExists()

            press("Cancel the visit")
            assertEquals("support/office-visits/cancel", sent.last().first)
            onNodeWithText("Cancelled").assertExists()
            onNodeWithText("Book a visit").assertExists()
        }

    @Test
    fun a_visit_cancelled_by_the_office_says_why() =
        runComposeUiTest {
            listed = listOf(describe(state = "CancelledByOffice", extra = """"reason": "Water","""))
            openVisits()
            onNodeWithText("Cancelled by the office").assertExists()
            onNodeWithText("The office says: Water").assertExists()
            onNodeWithText("Change the time").assertDoesNotExist()
        }

    @Test
    fun without_an_office_or_a_free_time_the_team_can_be_written_to() =
        runComposeUiTest {
            offices = emptyList()
            openVisits()
            press("Book a visit")
            onNodeWithText("There is no office to visit yet. Write to the team instead.").assertExists()

            onNodeWithContentDescription("Back").performClick()
            waitForIdle()
            offices = listOf("o1" to "Invented office")
            times = emptyList()
            press("Book a visit")
            onNodeWithText("No time is free now. Look again later, or write to the team.").assertExists()
        }

    @Test
    fun another_office_shows_its_own_times() =
        runComposeUiTest {
            offices = listOf("o1" to "Invented office", "o2" to "Drawn office")
            openVisits()
            press("Book a visit")
            press("Drawn office")
            assertEquals("support/offices/o2/times?", asked.last())
        }

    @Test
    fun a_booked_visit_stays_readable_without_internet() =
        runComposeUiTest {
            listed = listOf(describe())
            openVisits()
            isOnline = false
            press("Cancel the visit")
            onNodeWithText("Booked").assertExists()
            onNodeWithText("1 Invented Road").assertExists()

            press("Change the time")
            isOnline = true
            press("Try again")
            onNodeWithText(clock(FIRST)).assertExists()
        }
}
