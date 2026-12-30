package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.encodedPath
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.toList
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import platform.app.account.Session
import platform.app.emergency.BloodGroup
import platform.app.emergency.CrashStep
import platform.app.emergency.MedicalBook
import platform.app.emergency.MedicalCard
import platform.app.emergency.isHelpNeeded
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue

@OptIn(ExperimentalTestApi::class, ExperimentalCoroutinesApi::class)
class MedicalCardTest : ScreenTest() {
    private val safe = MemoryStorage()
    private var account = "a1"
    private val sent = mutableListOf<String>()
    private val full = MedicalCard("Salma", BloodGroup.BPositive, "Penicillin", "Insulin")

    private val answer: Answer = { request ->
        sent += request.url.toString() + request.body.toByteArray().decodeToString()
        when (request.url.encodedPath.removePrefix("/api/")) {
            "accounts/connect/token" -> json("""{ "access_token": "a", "refresh_token": "r" }""")
            "accounts/account" -> json("""{ "id": "$account", "number": null, "name": "Salma Akter" }""")
            else -> json("{}")
        }
    }

    private fun session() = Session(safe, fakeServer(answer = answer))

    private suspend fun Session.enter(id: String) {
        account = id
        signIn(emptyMap())
        readAccount()
    }

    private fun ComposeUiTest.tap(text: String) {
        onNode(hasText(text) and hasClickAction()).performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.type(
        label: String,
        text: String,
    ) {
        onNode(hasText(label) and hasSetTextAction()).performScrollTo().performTextInput(text)
        waitForIdle()
    }

    private fun ComposeUiTest.openCard() {
        tap("Help")
        press("Medical card")
    }

    @Test
    fun a_kept_card_is_there_after_a_restart_and_a_deleted_one_is_gone() {
        MedicalBook(safe, session()).keep(full.copy(name = " Salma "))
        val book = MedicalBook(safe, session())
        assertEquals(full, book.card.value)
        book.delete()
        assertNull(book.card.value)
        assertNull(MedicalBook(safe, session()).card.value)
    }

    @Test
    fun a_card_with_only_a_name_is_empty_and_is_not_kept() {
        val book = MedicalBook(safe, session())
        book.keep(full)
        book.keep(MedicalCard("Salma", allergies = "  "))
        assertNull(book.card.value)
        assertNull(safe.read("medical-card"))
    }

    @Test
    fun a_broken_saved_card_counts_as_no_card() {
        safe.write("medical-card", "{ broken")
        assertNull(MedicalBook(safe, session()).card.value)
    }

    @Test
    fun a_card_made_without_an_account_goes_to_the_first_person_who_signs_in() =
        runTest {
            val session = session()
            val book = MedicalBook(safe, session)
            book.keep(full)
            backgroundScope.launch { book.keepClean() }
            session.enter("a1")
            runCurrent()
            assertEquals("a1", book.card.value?.owner)
        }

    @Test
    fun a_card_stays_after_the_account_is_closed_until_somebody_else_signs_in() =
        runTest {
            val session = session()
            val book = MedicalBook(safe, session)
            backgroundScope.launch { book.keepClean() }
            session.enter("a1")
            runCurrent()
            book.keep(full)
            session.signOut()
            runCurrent()
            assertNotNull(book.card.value)
            book.keep(full.copy(allergies = "Nuts"))
            assertEquals("a1", book.card.value?.owner)
            session.enter("a2")
            runCurrent()
            assertNull(book.card.value)
            assertNull(safe.read("medical-card"))
        }

    @Test
    fun help_is_needed_from_the_question_until_the_page_is_closed() =
        runTest {
            val crash = MutableStateFlow<CrashStep?>(null)
            val shake = MutableStateFlow<CrashStep?>(null)
            val seen = mutableListOf<Boolean>()
            backgroundScope.launch(UnconfinedTestDispatcher(testScheduler)) { isHelpNeeded(crash, shake).toList(seen) }
            crash.value = CrashStep.Asking(3)
            crash.value = CrashStep.Unanswered
            crash.value = null
            shake.value = CrashStep.Unanswered
            shake.value = null
            assertEquals(listOf(false, true, false, true, false), seen)
        }

    @Test
    fun a_person_writes_a_card_that_a_helper_reads_on_the_emergency_page() =
        runComposeUiTest {
            setContent { App(fakeDevice(safeStorage = safe, answer = answer)) }
            waitForIdle()
            openCard()
            onNodeWithText("Save on this phone").assertIsNotEnabled()
            onNodeWithText("Delete the card").assertDoesNotExist()
            press("AB\u2212")
            type("Allergies", "Penicillin")
            type("Medicines", "Insulin")
            press("Save on this phone")
            onNodeWithText("Saved on this phone.").assertExists()
            onNodeWithText("Save on this phone").assertIsNotEnabled()
            tap("SOS")
            onNodeWithText("For the person who helps").assertExists()
            onNodeWithText("AB\u2212").assertExists()
            onNodeWithText("Penicillin").assertExists()
            onNodeWithText("Insulin").assertExists()
            assertTrue(sent.none { "Penicillin" in it || "Insulin" in it || "AbNegative" in it })
        }

    @Test
    fun a_deleted_card_leaves_the_form_and_the_emergency_page() =
        runComposeUiTest {
            MedicalBook(safe, session()).keep(full)
            setContent { App(fakeDevice(safeStorage = safe, answer = answer)) }
            waitForIdle()
            openCard()
            press("Delete the card")
            onNodeWithText("Penicillin").assertDoesNotExist()
            onNodeWithText("Delete the card").assertDoesNotExist()
            tap("SOS")
            onNodeWithText("For the person who helps").assertDoesNotExist()
        }

    @Test
    fun a_field_takes_only_as_many_letters_as_the_setting_allows() =
        runComposeUiTest {
            setContent { App(fakeDevice(safeStorage = safe, answer = answer)) }
            waitForIdle()
            openCard()
            type("Allergies", "n".repeat(300))
            press("Save on this phone")
            assertEquals(
                200,
                MedicalBook(safe, session())
                    .card.value
                    ?.allergies
                    ?.length,
            )
        }
}
