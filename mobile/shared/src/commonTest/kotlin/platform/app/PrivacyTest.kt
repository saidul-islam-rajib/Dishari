package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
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
import kotlinx.io.buffered
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.files.SystemTemporaryDirectory
import kotlinx.io.readString
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.jsonObject
import platform.app.accident.ShareSheet
import platform.app.account.Session
import platform.app.files.BuiltInFiles
import platform.app.privacy.readPrivacy
import platform.app.reporting.ShotFolder
import platform.app.riding.SUDDEN_MOVES
import platform.app.storage.MemoryStorage
import platform.app.texts.readTexts
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.uuid.Uuid

private class KeepingShare(
    private val opens: Boolean,
) : ShareSheet {
    val files = mutableListOf<Pair<String, String>>()

    override suspend fun open(
        title: String,
        text: String,
        files: List<Path>,
        type: String,
    ): Boolean {
        this.files += type to SystemFileSystem.source(files.single()).buffered().use { it.readString() }
        return opens
    }
}

@OptIn(ExperimentalTestApi::class)
class PrivacyTest : ScreenTest() {
    private val sent = mutableListOf<Pair<String, String>>()
    private val safe = MemoryStorage()
    private val storage = MemoryStorage()
    private val folder = Path(SystemTemporaryDirectory, "own-data-${Uuid.random()}")
    private var contact = """"number": "+8801700000000""""
    private var silent: String? = null
    private var problem: String? = null
    private var talks = "[]"
    private val dataPaths = runBlocking { BuiltInFiles.readPrivacy() }.sources.map { "${it.service}/${it.path}" }

    private val answer: Answer = answer@{ request ->
        val path = request.url.encodedPath.removePrefix("/api/")
        if (request.method != HttpMethod.Get) sent += path to request.body.toByteArray().decodeToString()

        when (path) {
            silent -> {
                json("""{ "errors": [{ "code": "server.failed" }] }""", HttpStatusCode.ServiceUnavailable)
            }

            "accounts/connect/token" -> {
                json("""{ "access_token": "a", "refresh_token": "r" }""")
            }

            "accounts/account" -> {
                json("""{ "id": "a1", $contact, "name": "Salma" }""")
            }

            "accounts/account/age" -> {
                json("""{ "stated": true }""")
            }

            "accounts/phones" -> {
                json("""{ "phoneId": "p1", "key": "k" }""")
            }

            "accounts/codes" -> {
                json("""{ "requestId": "r1", "digits": 6, "channels": ["Sms"], "resendAt": "2020-01-01T00:00:00Z" }""")
            }

            "accounts/account/data/delete" -> {
                problem?.let {
                    return@answer json(
                        """{ "errors": [{ "code": "$it", "field": "code" }] }""",
                        HttpStatusCode.BadRequest,
                    )
                }
                json("", HttpStatusCode.NoContent)
            }

            in dataPaths -> {
                json("""{ "madeAt": "2027-01-01T04:00:00Z", "parts": { "from": "$path" } }""")
            }

            "support/tickets" -> {
                json(talks)
            }

            "support/alerts" -> {
                json("""{ "messages": [] }""")
            }

            else -> {
                if (path.startsWith("support/") || path.startsWith("accounts/account/")) json("[]") else json("{}")
            }
        }
    }

    private fun ComposeUiTest.open(
        share: ShareSheet = KeepingShare(true),
        isSignedIn: Boolean = true,
    ) {
        if (isSignedIn) {
            val session = Session(safe, fakeServer(answer = answer))
            runBlocking {
                session.signIn(emptyMap())
                session.readAccount()
            }
        }
        setContent {
            App(fakeDevice(storage, safe, ownData = ShotFolder(folder), share = share, answer = answer))
        }
        waitForIdle()
        onNode(hasText("Account") and hasClickAction()).performClick()
        waitForIdle()
        press("Your privacy")
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.askToClose() {
        press("Close my account")
        press("Send me a code")
        onNodeWithText("Code").performScrollTo().performTextInput("12 34 56")
        waitForIdle()
    }

    @Test
    fun one_file_holds_the_answer_of_every_service() =
        runComposeUiTest {
            val share = KeepingShare(true)
            open(share)
            press("Get my data")

            val (type, text) = share.files.single()
            assertEquals("application/json", type)
            val file = Json.parseToJsonElement(text).jsonObject
            val sources = runBlocking { BuiltInFiles.readPrivacy() }.sources
            assertEquals(setOf("madeAt") + sources.map { it.name }, file.keys)
            sources.forEach { assertTrue("${it.service}/${it.path}" in file.getValue(it.name).toString()) }
        }

    @Test
    fun a_service_without_an_answer_gives_no_half_file() =
        runComposeUiTest {
            val share = KeepingShare(true)
            silent = "support/own-data"
            open(share)
            press("Get my data")
            assertTrue(share.files.isEmpty())

            silent = null
            press("Get my data")
            assertEquals(1, share.files.size)
        }

    @Test
    fun a_phone_without_an_app_for_files_says_so() =
        runComposeUiTest {
            open(KeepingShare(false))
            press("Get my data")
            onNodeWithText("No app on this phone can take the file.", substring = true).assertExists()
        }

    @Test
    fun the_account_is_closed_with_a_code_and_the_phone_is_signed_out() =
        runComposeUiTest {
            open()
            askToClose()
            press("Close my account for ever")

            val asked = sent.single { it.first == "accounts/codes" }.second
            assertTrue(""""number":"+8801700000000"""" in asked)
            val closed = sent.single { it.first == "accounts/account/data/delete" }.second
            assertTrue(""""requestId":"r1","code":"123456"""" in closed, closed)
            assertFalse(Session(safe, fakeServer(answer = answer)).state.value.isSignedIn)
            onNodeWithText("Open your account to get your data or to close the account.").assertExists()
        }

    @Test
    fun a_person_with_only_an_email_gets_the_code_there() =
        runComposeUiTest {
            contact = """"email": "salma@example.com""""
            open()
            askToClose()
            onNodeWithText("We sent a code to salma@example.com.", substring = true).assertExists()
            assertTrue(""""email":"salma@example.com"""" in sent.single { it.first == "accounts/codes" }.second)
        }

    @Test
    fun a_change_of_mind_closes_nothing_and_needs_a_new_code() =
        runComposeUiTest {
            open()
            askToClose()
            press("Keep my account")
            assertTrue(sent.none { it.first == "accounts/account/data/delete" })

            press("Close my account")
            onNodeWithText("Send me a code").assertExists()
        }

    @Test
    fun a_wrong_code_keeps_the_account() =
        runComposeUiTest {
            problem = "codes.wrong"
            open()
            askToClose()
            press("Close my account for ever")
            assertTrue(Session(safe, fakeServer(answer = answer)).state.value.isSignedIn)
            onNodeWithText("Close my account for ever").assertExists()
        }

    @Test
    fun open_questions_are_named_before_closing() =
        runComposeUiTest {
            talks =
                """[{ "ticket": { "id": "t1", "number": 1001, "kind": "App", "state": "Open",
                    "openedAt": "2027-01-01T04:00:00Z", "changedAt": "2027-01-01T04:00:00Z" }, "messages": [] }]"""
            open()
            press("Close my account")
            onNodeWithText("You have open questions to the team: 1.", substring = true).assertExists()
        }

    @Test
    fun without_an_account_the_choices_and_what_is_kept_still_show() =
        runComposeUiTest {
            open(isSignedIn = false)
            val texts = runBlocking { BuiltInFiles.readTexts("en") }
            press(texts.write("app.shares.$SUDDEN_MOVES"))
            runBlocking { BuiltInFiles.readPrivacy() }.kept.forEach {
                onNodeWithText(texts.write("app.kept.${it.key}")).assertExists()
            }
            onNodeWithText("{days}", substring = true).assertDoesNotExist()
            onNodeWithText("null days", substring = true).assertDoesNotExist()
            onNodeWithText("Get my data").assertDoesNotExist()
        }
}
