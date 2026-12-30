package platform.app

import androidx.compose.ui.test.ComposeTimeoutException
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.printToString
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.respond
import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.coroutines.runBlocking
import kotlinx.io.IOException
import org.jetbrains.compose.resources.decodeToImageBitmap
import platform.app.account.Session
import platform.app.collecting.RECORD_RIDES
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

private const val DOT =
    "89504e470d0a1a0a0000000d4948445200000001000000010802000000907753de" +
        "0000000c49444154789c63606060000000040001f61738550000000049454e44ae426082"

@OptIn(ExperimentalTestApi::class)
class FindCardTest : ScreenTest() {
    private val sent = mutableListOf<String>()
    private val asked = mutableListOf<String>()
    private var isOnline = true
    private var picture = DOT
    private var refusal: HttpStatusCode? = null
    private var finds = mutableListOf(describe("f1"), describe("f2"))

    private fun describe(
        id: String,
        state: String = "Checked",
        isHidden: Boolean = false,
    ) = """{ "id": "$id", "type": "pothole", "files": [{ "id": "p-$id", "kind": "Picture", "state": "$state",
        "hidden": $isHidden }] }"""

    private fun ComposeUiTest.start(right: String = RECORD_RIDES) {
        val safe = MemoryStorage()
        val evidence = FakeEvidence()
        val answer: Answer = answer@{ request ->
            val path = request.url.encodedPath.removePrefix("/api/")
            asked += path
            when {
                path == "accounts/account/permissions" -> {
                    json("""["$right"]""")
                }

                path == "evidence/finds" -> {
                    json(finds.joinToString(",", "[", "]"))
                }

                path == "evidence/finds/answer" -> {
                    if (!isOnline) throw IOException("no internet")
                    sent += request.body.toByteArray().decodeToString()
                    refusal?.let { return@answer json("""{ "errors": [{ "code": "reviews.decided_later" }] }""", it) }
                    json("")
                }

                path.endsWith("/file") -> {
                    respond(picture.hexToByteArray())
                }

                else -> {
                    evidence.answer(this, request)
                }
            }
        }
        runBlocking { Session(safe, fakeServer(answer = answer)).signIn(emptyMap()) }
        val device = fakeDevice(safeStorage = safe, answer = answer)
        setContent { App(device) }
        waitUntil(timeoutMillis = 10_000) { "accounts/account/permissions" in asked }
        waitForIdle()
    }

    private fun ComposeUiTest.await(text: String) =
        try {
            waitUntil(timeoutMillis = 10_000) { onAllNodesWithText(text).fetchSemanticsNodes().isNotEmpty() }
        } catch (late: ComposeTimeoutException) {
            throw AssertionError("$text is missing on: ${onRoot().printToString()}", late)
        }

    private fun ComposeUiTest.press(text: String) {
        await(text)
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    @Test
    fun thePictureOfTheTestIsARealPicture() = assertEquals(1, DOT.hexToByteArray().decodeToImageBitmap().width)

    @Test
    fun eachPictureIsAnsweredAndTheNextOneFollows() =
        runComposeUiTest {
            start()
            await("Yes, it is")
            onNodeWithContentDescription("Picture from your ride").performScrollTo().assertExists()
            onNodeWithText("More to look at: 1").assertExists()
            press("Yes, it is")
            finds.removeAt(0)
            waitUntil(timeoutMillis = 10_000) { sent.size == 1 }
            waitUntil(timeoutMillis = 10_000) {
                onAllNodesWithText("More to look at: 1").fetchSemanticsNodes().isEmpty()
            }
            finds.clear()
            press("No, only a shadow or something else")
            waitUntil(timeoutMillis = 10_000) {
                onAllNodesWithText("Yes, it is").fetchSemanticsNodes().isEmpty()
            }

            assertEquals(
                listOf("""{"id":"f1","answer":"Yes"}""", """{"id":"f2","answer":"No"}"""),
                sent,
            )
        }

    @Test
    fun anAnswerThatCannotBeSentCanBeGivenAgain() =
        runComposeUiTest {
            finds = mutableListOf(describe("f1"))
            isOnline = false
            start()
            press("I’m not sure")
            await("There is no internet right now. Try again when you are connected.")
            assertTrue(sent.isEmpty())

            isOnline = true
            finds.clear()
            press("I’m not sure")
            waitUntil(timeoutMillis = 10_000) { sent.size == 1 }
        }

    @Test
    fun aFindThatTheTeamDecidedMeanwhileGoesAway() =
        runComposeUiTest {
            finds = mutableListOf(describe("f1"))
            refusal = HttpStatusCode.Conflict
            start()
            await("Yes, it is")
            finds.clear()
            press("Yes, it is")
            waitUntil(timeoutMillis = 10_000) {
                onAllNodesWithText("Yes, it is").fetchSemanticsNodes().isEmpty()
            }
        }

    @Test
    fun aBrokenPictureCannotBeJudged() =
        runComposeUiTest {
            picture = "00"
            start()
            await("The picture can’t be shown now.")
            onNodeWithText("Yes, it is").assertDoesNotExist()
        }

    @Test
    fun hiddenOrUncheckedPicturesAreNotAskedAbout() =
        runComposeUiTest {
            finds = mutableListOf(describe("f1", isHidden = true), describe("f2", state = "Received"))
            start()
            waitUntil(timeoutMillis = 10_000) { "evidence/finds" in asked }
            waitForIdle()
            onNodeWithText("Is this a danger?", substring = true).assertDoesNotExist()
        }

    @Test
    fun peopleWhoDoNotFilmAreNeverAsked() =
        runComposeUiTest {
            start(right = "holes.visit")
            waitForIdle()
            onNodeWithText("Is this a danger?", substring = true).assertDoesNotExist()
            assertTrue("evidence/finds" !in asked)
        }
}
