package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsOff
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isToggleable
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.test.runTest
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.Answer
import platform.app.agreements.Answers
import platform.app.agreements.Document
import platform.app.agreements.GivenAnswers
import platform.app.agreements.LOCATION
import platform.app.agreements.readAgreements
import platform.app.files.AppFiles
import platform.app.files.BuiltInFiles
import platform.app.location.Access
import platform.app.riding.RIDE_COUNTS
import platform.app.riding.SUDDEN_MOVES
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Instant

@OptIn(ExperimentalTestApi::class)
class FirstUseTest : ScreenTest() {
    private val noon = Instant.parse("2026-12-29T06:00:00Z")

    private fun answer(
        id: String,
        key: String = "a",
        sent: Boolean = false,
    ) = Answer(id, key, 1, true, "en", noon, sent)

    private fun ComposeUiTest.press(name: String) {
        onNode(hasText(name) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.openTab(name: String) = onNode(hasText(name) and hasClickAction()).performClick()

    @Test
    fun the_screens_come_in_order_and_the_phone_is_asked_only_after_a_yes() =
        runComposeUiTest {
            val location = FakeLocation(answer = Access.Exact)
            val device = fakeDevice(location = location, isNew = true)
            setContent { App(device) }

            onNodeWithText("What the warnings can't do").assertIsDisplayed()
            onNodeWithText("Step 1 of 5").assertIsDisplayed()
            press("I understand")
            onNodeWithText("How we use your data").assertIsDisplayed()
            press("I understand")
            onNodeWithText("Use my location").assertIsDisplayed()
            assertEquals(0, location.asked)
            press("Yes, I agree")

            assertEquals(1, location.asked)
            onNodeWithText("Help the warnings get better").assertIsDisplayed()
            press("Not now")
            onNodeWithText("Help us find dangerous places").assertIsDisplayed()
            press("Not now")
            onNode(hasText("Map") and hasClickAction()).assertIsDisplayed()
        }

    @Test
    fun a_no_asks_the_phone_for_nothing_and_the_app_still_opens() =
        runComposeUiTest {
            val location = FakeLocation()
            val device = fakeDevice(location = location, isNew = true)
            setContent { App(device) }
            press("I understand")
            press("I understand")
            press("Not now")
            press("Not now")
            press("Not now")

            onNode(hasText("Map") and hasClickAction()).assertIsDisplayed()
            assertEquals(0, location.asked)
            assertFalse(
                device.answers.given.value
                    .isAccepted(LOCATION),
            )
        }

    @Test
    fun an_app_closed_halfway_goes_on_where_it_stopped() =
        runComposeUiTest {
            val storage = MemoryStorage()
            Answers(storage).give(Agreement("limits", AgreementKind.Notice, 1), true, "en")
            setContent { App(fakeDevice(storage, isNew = true)) }
            onNodeWithText("Step 2 of 5").assertIsDisplayed()
        }

    @Test
    fun a_changed_agreement_is_asked_again() =
        runComposeUiTest {
            val files =
                AppFiles {
                    if (it == "agreements/agreements.json") {
                        """[{ "key": "privacy", "kind": "Notice", "version": 2 }]"""
                    } else {
                        BuiltInFiles.read(it)
                    }
                }
            setContent { App(fakeDevice(files = files)) }
            onNodeWithText("How we use your data").assertIsDisplayed()
            press("I understand")
            openTab("Settings")
            onNode(hasText("Use my location") and isToggleable()).assertDoesNotExist()
        }

    @Test
    fun the_answer_can_change_later_in_the_settings() =
        runComposeUiTest {
            val location = FakeLocation(answer = Access.Rough)
            val device = fakeDevice(location = location)
            setContent { App(device) }
            openTab("Settings")
            onNode(hasText("Use my location") and isToggleable()).assertIsOff()

            onNode(hasText("Use my location") and isToggleable()).performClick()
            onNode(hasText("Use my location") and isToggleable()).assertIsOn()
            assertEquals(1, location.asked)
            onNodeWithText("The phone gives only a rough location. Warnings need the exact one.").assertExists()

            location.state.value = Access.Refused
            press("Open the phone's settings")
            assertEquals(1, location.opened)

            location.state.value = Access.NotAsked
            press("Ask the phone")
            assertEquals(2, location.asked)

            location.state.value = Access.Exact
            waitForIdle()
            onNodeWithText("Open the phone's settings").assertDoesNotExist()

            onNode(hasText("Use my location") and isToggleable()).performClick()
            onNode(hasText("Use my location") and isToggleable()).assertIsOff()
            onNode(hasText("Use my location") and isToggleable()).performClick()
            assertEquals(2, location.asked)
        }

    @Test
    fun the_texts_can_be_read_again() =
        runComposeUiTest {
            setContent { App(fakeDevice()) }
            openTab("Settings")
            press("What the warnings can't do")
            onNodeWithText("Silence doesn't mean the road is safe.").assertIsDisplayed()
            onNodeWithText("Close").performClick()
            onNodeWithText("Silence doesn't mean the road is safe.").assertDoesNotExist()
        }

    @Test
    fun every_first_use_text_can_be_read() =
        runTest {
            val agreements = BuiltInFiles.readAgreements()
            assertEquals(
                listOf("limits", "privacy", LOCATION, RIDE_COUNTS, SUDDEN_MOVES),
                agreements.firstUse.map { it.key },
            )
            agreements.all.forEach { assertTrue(agreements.read(it.key, "bn").parts.isNotEmpty()) }
            assertFailsWith<Exception> { agreements.read("nothing", "bn") }
            assertFailsWith<Exception> { agreements.read("nothing", "en") }
        }

    @Test
    fun a_document_has_a_title_text_and_points() =
        assertEquals(
            Document("Title", listOf(Document.Part("Text", false), Document.Part("Point", true))),
            Document.parse("# Title\r\n\r\nText\n\n- Point\n"),
        )

    @Test
    fun answers_not_sent_yet_are_all_kept() {
        val given = GivenAnswers().add(answer("1")).add(answer("2")).add(answer("3", "b"))
        assertEquals(listOf("1", "2", "3"), given.all.map { it.answerId })

        val sent = given.markSent(setOf("1", "2"))
        assertEquals(listOf("2", "3"), sent.all.map { it.answerId })
        assertEquals(listOf("3", "4"), sent.add(answer("4")).all.map { it.answerId })
    }

    @Test
    fun answers_stay_after_a_restart_with_their_time() {
        val storage = MemoryStorage()
        val answers = Answers(storage) { noon }
        answers.give(Agreement("a", AgreementKind.Consent, 3), true, "bn")
        val id =
            answers.given.value.all
                .single()
                .answerId
        answers.markSent(setOf(id))
        assertEquals(listOf(Answer(id, "a", 3, true, "bn", noon, true)), Answers(storage).given.value.all)
    }
}
