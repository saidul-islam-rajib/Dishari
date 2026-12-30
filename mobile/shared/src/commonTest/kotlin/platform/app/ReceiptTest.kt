package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.runBlocking
import kotlinx.io.files.Path
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.account.Session
import platform.app.reporting.ShotFolder
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.uuid.Uuid

private const val TRIP = """{ "kind": "trip", "orderId": "o1", "at": "2026-12-29T03:06:00Z", "isCash": true,
    "pricePaisa": 16000, "discountPaisa": 2000, "finesPaisa": 2000, "paidPaisa": 16000, "backPaisa": 500 }"""
private const val PASS = """{ "kind": "pass<b>", "orderId": "o2", "at": "2026-12-20T03:06:00Z", "way": "nagad",
    "paidPaisa": 120000 }"""

@OptIn(ExperimentalTestApi::class)
class ReceiptTest : ScreenTest() {
    private val server = FakeMoney()
    private val safe = MemoryStorage()

    private fun ComposeUiTest.open(share: KeepingShare = KeepingShare(true)) {
        val session = Session(safe, fakeServer(answer = server.answer))
        runBlocking {
            session.signIn(emptyMap())
            session.readAccount()
        }
        val folder = ShotFolder(Path(SystemTemporaryDirectory, "receipt-${Uuid.random()}"))
        val device = fakeDevice(MemoryStorage(), safe, ownData = folder, share = share, answer = server.answer)
        setContent { App(device) }
        waitForIdle()
        onNode(hasText("Account") and hasClickAction()).performClick()
        waitForIdle()
        press("Payments")
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.see(text: String) = onNodeWithText(text, substring = true).assertExists()

    @Test
    fun a_receipt_shows_every_part_and_can_be_sent() =
        runComposeUiTest {
            server.answers["receipts"] = """{ "items": [$TRIP], "hasMore": false }"""
            val share = KeepingShare(true)
            open(share)
            press("Trip")
            listOf("−Tk 20", "Discount, paid by", "Fine for a cancelled trip", "Paid, Cash", "Tk 5").forEach { see(it) }
            press("Save or send")

            val (type, page) = share.files.single()
            assertEquals("text/html", type)
            listOf("Number o1", "<td>−Tk 20</td>", "class=\"sum\"", "Came back to you").forEach {
                assertTrue(it in page, "$it is missing in $page")
            }
            assertTrue("{{" !in page, page)
        }

    @Test
    fun a_sold_thing_has_only_what_was_paid_and_strange_letters_stay_letters() =
        runComposeUiTest {
            server.answers["receipts"] = """{ "items": [$PASS], "hasMore": false }"""
            val share = KeepingShare(false)
            open(share)
            press("pass<b>")
            onNodeWithText("Price").assertDoesNotExist()
            see("Paid, Nagad")
            press("Save or send")
            assertTrue("pass&lt;b&gt;" in share.files.single().second)
            see("No app on this phone can take the file.")
        }

    @Test
    fun older_receipts_are_added_below() =
        runComposeUiTest {
            server.answers["receipts"] = """{ "items": [$TRIP], "hasMore": true }"""
            server.answers["receipts?"] = """{ "items": [$PASS], "hasMore": false }"""
            open()
            press("Show more")
            see("pass<b>")
            onNodeWithText("Show more").assertDoesNotExist()
            assertEquals("before=2026-12-29T03:06:00Z", server.find("receipts").last().replace("%3A", ":"))
        }

    @Test
    fun receipts_stay_readable_without_internet() =
        runComposeUiTest {
            server.answers["receipts"] = """{ "items": [$TRIP], "hasMore": false }"""
            open()
            see("Tk 160")
            server.isOnline = false
            onNodeWithContentDescription("Back").performClick()
            waitForIdle()
            press("Payments")
            see("Tk 160")
        }

    @Test
    fun a_new_person_sees_a_kind_empty_page() =
        runComposeUiTest {
            open()
            see("Your receipts will show up here after the first payment.")
            onNodeWithText("Saved cards").assertDoesNotExist()
        }

    @Test
    fun a_saved_card_can_be_taken_away() =
        runComposeUiTest {
            server.answers["cards"] = """[{ "id": "c1", "way": "card", "lastDigits": "4242" }]"""
            server.answers["cards/remove"] = "[]"
            open()
            see("Card, ends with 4242")
            press("Remove")
            onNodeWithText("Saved cards").assertDoesNotExist()
            assertEquals("""{"id":"c1"}""", server.find("cards/remove").single())
        }
}
