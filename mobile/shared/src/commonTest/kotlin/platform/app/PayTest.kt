package platform.app

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.platform.UriHandler
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.runBlocking
import kotlinx.io.files.Path
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.account.Session
import platform.app.files.BuiltInFiles
import platform.app.money.PayPage
import platform.app.money.writeTaka
import platform.app.reporting.ShotFolder
import platform.app.storage.MemoryStorage
import platform.app.texts.LocalTexts
import platform.app.texts.readTexts
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.uuid.Uuid

private const val LOOK = "charges/trip/o1/look"
private const val PAY = "charges/pay"
private const val ALL_WAYS = """[{ "key": "bkash" }, { "key": "card", "canSave": true }, { "key": "bank" }]"""

private fun charge(
    state: String = "Open",
    ways: String = ALL_WAYS,
    extra: String = "",
) = """{ "kind": "trip", "orderId": "o1", "paisa": 24650, "state": "$state", "ways": $ways $extra }"""

@OptIn(ExperimentalTestApi::class)
class PayTest : ScreenTest() {
    private val server = FakeMoney().apply { answers[LOOK] = charge() }
    private val safe = MemoryStorage()
    private val opened = mutableListOf<String>()
    private val receipts = mutableListOf<String>()

    private fun ComposeUiTest.open() {
        val session = Session(safe, fakeServer(answer = server.answer))
        val device =
            fakeDevice(
                MemoryStorage(),
                safe,
                ownData = ShotFolder(Path(SystemTemporaryDirectory, "pay-${Uuid.random()}")),
                answer = server.answer,
            )
        val parts =
            runBlocking {
                session.signIn(emptyMap())
                session.readAccount()
                device.open()
            }
        val texts = runBlocking { BuiltInFiles.readTexts() }
        val links =
            object : UriHandler {
                override fun openUri(uri: String) {
                    opened += uri
                }
            }
        showDesigned {
            CompositionLocalProvider(LocalTexts provides texts, LocalUriHandler provides links) {
                PayPage(parts, "trip", "o1", { kind, id -> receipts += "$kind/$id" }) {}
            }
        }
        waitForIdle()
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.see(text: String) = onNodeWithText(text).assertExists()

    @Test
    fun a_payment_opens_the_page_of_the_company_and_ends_with_a_receipt() =
        runComposeUiTest {
            server.answers[PAY] = charge(extra = """, "page": "https://pay.example/1"""")
            open()
            see("Tk 246.50")
            press("Pay Tk 246.50 with bKash")

            assertEquals(listOf("https://pay.example/1"), opened)
            val body = server.find(PAY).single()
            assertTrue("\"way\":\"bkash\"" in body && "\"keepsCard\":false" in body && "246" !in body, body)
            see("Finish paying with bKash")
            press("Open the page again")
            assertEquals(2, opened.size)

            server.answers[LOOK] = charge("Paid")
            press("Look again")
            see("Payment received")
            press("Receipt")
            assertEquals(listOf("trip/o1"), receipts)
        }

    @Test
    fun a_payment_on_its_way_can_not_be_paid_again() =
        runComposeUiTest {
            server.answers[LOOK] = charge(ways = "[]", extra = """, "isWaiting": true""")
            open()
            see("Your payment is on its way")
            onNodeWithText("Pay with").assertDoesNotExist()
        }

    @Test
    fun a_refused_payment_says_that_nothing_was_taken() =
        runComposeUiTest {
            server.answers[PAY] = charge(extra = """, "page": "https://pay.example/1"""")
            open()
            press("Pay Tk 246.50 with bKash")
            server.answers[LOOK] = charge(extra = """, "hasFailed": true""")
            press("Look again")
            see("The payment didn't go through. No money was taken. Try again or choose another way.")
            see("Pay Tk 246.50 with bKash")
        }

    @Test
    fun another_way_can_be_chosen_before_the_first_one_is_done() =
        runComposeUiTest {
            server.answers[PAY] = charge(extra = """, "page": "https://pay.example/1"""")
            open()
            press("Pay Tk 246.50 with bKash")
            press("Choose another way")
            see("Pay with")
        }

    @Test
    fun a_card_is_kept_only_when_the_person_asks() =
        runComposeUiTest {
            open()
            onNodeWithText("Remember this card").assertDoesNotExist()
            press("Card")
            press("Pay Tk 246.50 with Card")
            press("Remember this card")
            press("Pay Tk 246.50 with Card")

            assertTrue("\"keepsCard\":false" in server.find(PAY)[0])
            assertTrue("\"keepsCard\":true" in server.find(PAY)[1])
        }

    @Test
    fun a_saved_card_can_be_used() =
        runComposeUiTest {
            server.answers["cards"] =
                """[{ "id": "c1", "way": "card", "lastDigits": "4242" }, { "id": "c2", "way": "x", "lastDigits": "1" }]"""
            open()
            press("Card")
            onNodeWithText("Card, ends with 1").assertDoesNotExist()
            press("Card, ends with 4242")
            onNodeWithText("Remember this card").assertDoesNotExist()
            press("Pay Tk 246.50 with Card")

            assertTrue("\"savedCard\":\"c1\"" in server.find(PAY).single())
        }

    @Test
    fun a_bank_transfer_shows_its_code_and_leaves_the_other_ways_open() =
        runComposeUiTest {
            server.answers[PAY] =
                charge(
                    extra = """, "bank": { "holder": "Team Sober", "bank": "City Bank", "branch": "Gulshan",
                        "number": "1234567891", "reference": "DSHAAAAAAAB", "until": "2027-01-06T04:00:00Z" }""",
                )
            open()
            press("Bank transfer")
            press("Pay Tk 246.50 with Bank transfer")
            onNodeWithText("DSHAAAAAAAB", substring = true).assertExists()
            see("Pay with")
            assertTrue(opened.isEmpty())
        }

    @Test
    fun what_is_over_can_not_be_paid() =
        runComposeUiTest {
            server.answers[LOOK] = charge("Expired", "[]")
            open()
            see("The time to pay is over. If you still paid, the money comes back by itself.")
            onNodeWithText("Receipt").assertDoesNotExist()
        }

    @Test
    fun a_closed_shop_says_so() =
        runComposeUiTest {
            server.answers[LOOK] = charge(ways = "[]")
            open()
            see("No way to pay is open at the moment. Nothing is lost. Try again a little later.")
        }

    @Test
    fun without_internet_the_page_can_be_tried_again() =
        runComposeUiTest {
            server.isOnline = false
            open()
            server.isOnline = true
            press("Try again")
            see("Tk 246.50")
        }

    @Test
    fun a_silent_company_says_that_nothing_was_taken() =
        runComposeUiTest {
            server.refuse(PAY, "charges.company_silent")
            open()
            press("Pay Tk 246.50 with bKash")
            onNodeWithText("Nothing was taken.", substring = true).assertExists()
            assertTrue(opened.isEmpty())
        }

    @Test
    fun taka_are_written_as_people_write_them() {
        val written =
            mapOf(0L to "0", 5L to "0.05", 100L to "1", 99_999L to "999.99", 100_000L to "1,000") +
                mapOf(12_662_500L to "1,26,625", 1_234_567_890L to "1,23,45,678.90", -200L to "2")
        written.forEach { (paisa, words) -> assertEquals(words, writeTaka(paisa)) }
    }
}
