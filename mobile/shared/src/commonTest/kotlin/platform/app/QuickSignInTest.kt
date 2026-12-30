package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsOff
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isToggleable
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpMethod
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import io.ktor.http.parseUrlEncodedParameters
import kotlinx.coroutines.runBlocking
import platform.app.account.LockState
import platform.app.account.NoPhoneLock
import platform.app.account.PhoneLock
import platform.app.account.Session
import platform.app.account.Signature
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertContentEquals
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.test.assertTrue

private const val SWITCH = "Sign in with your finger or face"
private const val OPEN = "Continue as Salma"

private class FakeLock : PhoneLock {
    override var state = LockState.Ready
    var key: ByteArray? = byteArrayOf(1, 2, 3)
    var hasKey = false
    var signature: Signature = Signature.Given(byteArrayOf(7, 8, 9))
    var asked: ByteArray? = null

    override fun createKey(): ByteArray? = key?.also { hasKey = true }

    override suspend fun sign(
        question: ByteArray,
        reason: String,
    ): Signature = signature.also { asked = question }

    override fun removeKey() {
        hasKey = false
    }
}

@OptIn(ExperimentalTestApi::class)
class QuickSignInTest : ScreenTest() {
    private val sent = mutableListOf<Pair<String, String>>()
    private val refusals = mutableMapOf<String, String>()
    private val lock = FakeLock()

    private val answer: Answer = { request ->
        val path = request.url.encodedPath.removePrefix("/api/accounts/")
        val body = request.body.toByteArray().decodeToString()
        if (request.method != HttpMethod.Get) sent += path to body
        val refusal = refusals[path]

        when {
            refusal != null -> json("""{ "errors": [{ "code": "$refusal" }] }""", HttpStatusCode.Conflict)
            path == "connect/token" -> json("""{ "access_token": "a", "refresh_token": "r" }""")
            path == "account" -> json("""{ "id": "a1", "name": "Salma", "number": "+8801700000000" }""")
            path == "account/age" -> json("""{ "stated": true, "needsGuardian": false }""")
            path == "account/children" -> json("[]")
            path == "phones" -> json("""{ "phoneId": "p1" }""")
            path == "quick-keys/question" -> json("""{ "question": "BAUG" }""")
            else -> json("{}")
        }
    }

    private fun ComposeUiTest.open() {
        val safe = MemoryStorage()
        runBlocking { Session(safe, fakeServer(answer = answer)).signIn(emptyMap()) }
        setContent { App(fakeDevice(safeStorage = safe, answer = answer, lock = lock)) }
        waitForIdle()
        onNode(hasText("Account") and hasClickAction()).performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.toggle() = onNode(hasText(SWITCH) and isToggleable()).performScrollTo()

    private fun ComposeUiTest.switch() {
        toggle().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.shows(text: String) = onNodeWithText(text).performScrollTo().assertExists()

    @Test
    fun a_person_opens_the_account_again_without_a_code() =
        runComposeUiTest {
            open()
            switch()
            toggle().assertIsOn()
            assertTrue(""""publicKey":"AQID"""" in sent.last { it.first == "quick-keys" }.second)

            press("Sign out")
            press(OPEN)
            shows("+8801700000000")
            assertContentEquals(byteArrayOf(4, 5, 6), lock.asked)
            val form = sent.last { it.first == "connect/token" }.second.parseUrlEncodedParameters()
            assertEquals("quick_key", form["grant_type"])
            assertEquals("BwgJ", form["answer"])
        }

    @Test
    fun the_way_with_a_code_stays_after_a_finger_that_is_not_read() =
        runComposeUiTest {
            open()
            switch()
            press("Sign out")
            sent.clear()
            lock.signature = Signature.Stopped
            press(OPEN)
            assertTrue(sent.none { it.first == "connect/token" })
            shows(OPEN)
            shows("Send me a code")
        }

    @Test
    fun a_removed_key_is_forgotten_and_explained() =
        runComposeUiTest {
            open()
            switch()
            press("Sign out")
            lock.signature = Signature.KeyGone
            press(OPEN)
            shows("This phone can no longer open your account with your finger or face. Sign in with a code.")
            onNodeWithText(OPEN).assertDoesNotExist()
            assertTrue(!lock.hasKey)
        }

    @Test
    fun a_wrong_answer_keeps_the_button() =
        runComposeUiTest {
            open()
            switch()
            press("Sign out")
            refusals["connect/token"] = "quick_keys.wrong_answer"
            press(OPEN)
            shows("That didn't work. Try again, or sign in with a code.")
            shows(OPEN)
        }

    @Test
    fun it_can_be_switched_off_again() =
        runComposeUiTest {
            open()
            switch()
            switch()
            toggle().assertIsOff()
            assertEquals("quick-keys/drop", sent.last().first)
            assertTrue(!lock.hasKey)
            press("Sign out")
            onNodeWithText(OPEN).assertDoesNotExist()
        }

    @Test
    fun a_refused_key_is_not_kept() =
        runComposeUiTest {
            open()
            refusals["quick-keys"] = "quick_keys.switched_off"
            switch()
            shows("Signing in with your finger or face is switched off right now. Sign in with a code.")
            toggle().assertIsOff()
            assertTrue(!lock.hasKey)

            lock.key = null
            switch()
            shows("This phone can't be used to sign in with your finger or face.")
        }

    @Test
    fun a_phone_without_a_lock_is_asked_for_one() =
        runComposeUiTest {
            lock.state = LockState.NoLock
            open()
            toggle().assertIsNotEnabled()
            shows("Set a screen lock on your phone first, such as a PIN or fingerprint.")
        }

    @Test
    fun a_phone_that_cannot_do_it_shows_nothing() =
        runComposeUiTest {
            lock.state = LockState.NotPossible
            open()
            onNodeWithText(SWITCH).assertDoesNotExist()
            assertNull(NoPhoneLock.createKey())
            assertEquals(LockState.NotPossible, NoPhoneLock.state)
            assertEquals(Signature.KeyGone, runBlocking { NoPhoneLock.sign(byteArrayOf(), "") })
            NoPhoneLock.removeKey()
        }
}
