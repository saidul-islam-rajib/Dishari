package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.runBlocking
import kotlinx.datetime.LocalDate
import kotlinx.io.files.Path
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.account.Session
import platform.app.money.Days
import platform.app.money.OwnMoney
import platform.app.money.OwnPlaces
import platform.app.money.Period
import platform.app.money.Place
import platform.app.reporting.ShotFolder
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Instant
import kotlin.uuid.Uuid

private const val TOTALS = """{ "count": 2, "pricePaisa": 30000, "feePaisa": 3000, "tipPaisa": 2000,
    "cashPaisa": 14000, "earnedPaisa": 29000 }"""
private const val EARNED = """{ "totals": $TOTALS, "notReadyPaisa": 16000, "days": [
    { "day": "2026-12-30", "totals": { "earnedPaisa": 19000 } },
    { "day": "2026-12-29", "totals": { "earnedPaisa": 10000 } }] }"""
private const val WAYS = """[{ "key": "bkash" }, { "key": "bank", "fields": ["bank", "branch"] }]"""
private const val IN_USE = """{ "id": "p1", "way": "bkash", "lastDigits": "5678",
    "usableAt": "2026-12-01T04:00:00Z" }"""
private const val WAITING = """{ "id": "p2", "way": "nagad", "lastDigits": "1111",
    "usableAt": "2026-12-31T04:00:00Z" }"""

private fun own(
    ready: Int = 18_000,
    places: String = """{ "inUse": $IN_USE }""",
    payouts: String = "",
    extra: String = "",
) = """{ "owedPaisa": 20000, "readyPaisa": $ready, "leastPaisa": 5000, "places": $places, "ways": $WAYS,
    "payouts": { "items": [$payouts], "hasMore": false } $extra }"""

private fun payout(state: String) =
    """{ "id": "$state", "paisa": 9900, "state": "$state", "way": "bkash", "lastDigits": "5678",
        "madeAt": "2026-12-29T04:00:00Z" }"""

@OptIn(ExperimentalTestApi::class)
class EarningsTest : ScreenTest() {
    private val server = FakeMoney()
    private val safe = MemoryStorage()
    private val share = KeepingShare(true)

    init {
        server.people.rider = riderWith("Approved")
        server.answers["earnings?"] = EARNED
        server.answers["payouts"] = own()
    }

    private fun ComposeUiTest.open(vararg steps: String) {
        val session = Session(safe, fakeServer(answer = server.answer))
        runBlocking {
            session.signIn(emptyMap())
            session.readAccount()
        }
        val folder = ShotFolder(Path(SystemTemporaryDirectory, "earnings-${Uuid.random()}"))
        val device = fakeDevice(MemoryStorage(), safe, ownData = folder, share = share, answer = server.answer)
        setContent { App(device) }
        waitForIdle()
        press("Account")
        press("Earnings")
        steps.forEach { press(it) }
    }

    private fun ComposeUiTest.press(text: String) {
        val node = onNode(hasText(text) and hasClickAction())
        if (text != "Account") node.performScrollTo()
        node.performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.type(
        label: String,
        text: String,
    ) = onNode(hasText(label) and hasSetTextAction()).performScrollTo().performTextReplacement(text)

    private fun ComposeUiTest.see(text: String) =
        assertTrue(onAllNodesWithText(text, substring = true).fetchSemanticsNodes().isNotEmpty(), "$text is missing")

    private fun ComposeUiTest.ask() = onNode(hasText("Send it now") and hasClickAction()).performScrollTo()

    @Test
    fun earnings_show_every_part_and_each_day() =
        runComposeUiTest {
            open()
            listOf("Tk 290", "Tk 300", "−Tk 30", "Tk 20", "Tk 140 of the customers' money", "Tk 160 is not ready yet")
                .forEach { see(it) }
            see("30 December 2026")
            see("Tk 190")
        }

    @Test
    fun a_day_without_trips_says_so() =
        runComposeUiTest {
            server.answers["earnings?"] = """{ "totals": { "count": 0 } }"""
            open("Today")
            see("Nothing earned in this time.")
            assertEquals(2, server.find("earnings").size)
        }

    @Test
    fun a_customer_sees_no_earnings() =
        runComposeUiTest {
            server.people.rider = "null"
            val session = Session(safe, fakeServer(answer = server.answer))
            runBlocking {
                session.signIn(emptyMap())
                session.readAccount()
            }
            setContent { App(fakeDevice(MemoryStorage(), safe, answer = server.answer)) }
            waitForIdle()
            press("Account")
            onNodeWithText("Payments").assertExists()
            onNodeWithText("Earnings").assertDoesNotExist()
        }

    @Test
    fun a_rider_asks_for_the_money() =
        runComposeUiTest {
            server.answers["payouts/ask"] = own(ready = 0, payouts = payout("Sending"))
            open("Payouts")
            ask().assertIsEnabled()
            press("Send it now")
            assertEquals(1, server.find("payouts/ask").size)
            see("On its way")
            ask().assertIsNotEnabled()
            see("A payout is on its way. The next one can start after it.")
        }

    @Test
    fun fees_and_fines_are_shown_before_the_money_goes_out() =
        runComposeUiTest {
            server.answers["payouts"] = own(ready = 14_000, extra = """, "feesPaisa": 4000, "finesPaisa": 2000""")
            open("Payouts")
            listOf("Tk 200", "−Tk 40", "−Tk 20", "Tk 140").forEach { see(it) }
        }

    @Test
    fun each_reason_to_wait_is_explained() {
        val reasons =
            mapOf(
                own(ready = 4_999) to "We send from Tk 50.",
                own(places = "{}") to "Add the number that should get your money first.",
                own(places = """{ "waiting": $WAITING }""") to "Your new number is used a day after you added it.",
            )

        reasons.forEach { (answer, words) ->
            runComposeUiTest {
                server.answers["payouts"] = answer
                open("Payouts")
                ask().assertIsNotEnabled()
                see(words)
            }
        }
    }

    @Test
    fun a_refused_payout_says_where_the_money_is() =
        runComposeUiTest {
            server.answers["payouts"] = own(places = """{ "lastEnding": "Refused" }""", payouts = payout("Refused"))
            open("Payouts")
            see("Didn't arrive")
            see("Your money is back here.")
        }

    @Test
    fun a_bank_account_needs_its_bank_and_branch() =
        runComposeUiTest {
            server.answers["payouts"] = own(places = "{}")
            server.answers["payout-places"] = """{ "waiting": $WAITING }"""
            open("Payouts", "Add a number", "Bank transfer")
            type("Account number", "12 34-567")
            type("Name on the account", " Jamal Uddin ")
            type("Bank", "City Bank")
            val save = onNode(hasText("Save the number") and hasClickAction())
            save.performScrollTo().assertIsNotEnabled()
            type("Branch", "Gulshan")
            server.answers["payouts"] = own(places = """{ "waiting": $WAITING }""")
            press("Save the number")

            val body = server.find("payout-places").single()
            listOf("\"number\":\"1234567\"", "\"holder\":\"Jamal Uddin\"", "\"branch\":\"Gulshan\"").forEach {
                assertTrue(it in body, body)
            }
            see("Nagad, ends with 1111")
        }

    @Test
    fun a_wrong_number_keeps_the_page_open() =
        runComposeUiTest {
            server.refuse("payout-places", "request.wrong_format")
            open("Payouts", "Use another number")
            type("Phone number", "017")
            type("Name on the account", "Jamal")
            press("Save the number")
            onNodeWithText("Save the number").assertExists()
            assertEquals(1, server.find("payout-places").size)
        }

    @Test
    fun a_number_can_be_removed() =
        runComposeUiTest {
            server.answers["payout-places/remove"] = """{ "lastEnding": "Removed" }"""
            open("Payouts", "Remove")
            see("You removed your number.")
            ask().assertIsNotEnabled()
        }

    @Test
    fun fees_over_the_limit_are_paid_at_once() =
        runComposeUiTest {
            val charge = """{ "kind": "fee_owed", "orderId": "f1", "paisa": 50000, "state": "Open", "ways": [] }"""
            server.answers["fees-owed"] = """{ "paisa": 50000, "limitPaisa": 50000, "isOver": true }"""
            server.answers["fees-owed/pay"] = charge
            server.answers["charges/fee_owed/f1/look"] = charge
            open("Fees you owe")
            see("You reached the limit.")
            press("Pay now")
            see("Fees owed")
            onNodeWithContentDescription("Back").performClick()
            waitForIdle()
            see("you owe now")
        }

    @Test
    fun a_rider_without_fees_has_nothing_to_pay() =
        runComposeUiTest {
            server.answers["fees-owed"] = """{ "paisa": 0, "limitPaisa": 50000, "isOver": false }"""
            open("Fees you owe")
            see("You owe nothing.")
            onNodeWithText("Pay now").assertDoesNotExist()
        }

    @Test
    fun a_trip_that_is_checked_says_so_and_older_trips_follow() =
        runComposeUiTest {
            server.answers["earnings/orders?"] =
                """{ "items": [{ "kind": "trip", "orderId": "o1", "finishedAt": "2026-12-29T04:00:00Z",
                    "earnedPaisa": 13100, "state": "BeingChecked" }], "hasMore": true }"""
            open("Your trips")
            see("Being checked by the team")
            press("Show more")
            assertTrue("after=o1" in server.find("earnings/orders").last())
        }

    @Test
    fun a_statement_can_be_sent() =
        runComposeUiTest {
            server.answers["statement?"] =
                """{ "from": "2026-12-01", "to": "2026-12-30", "startPaisa": -500, "orders": $TOTALS,
                    "lines": [{ "part": "Orders", "paisa": 29000 }, { "part": "Payouts", "paisa": -18000 }],
                    "endPaisa": 10500, "madeAt": "2026-12-30T04:00:00Z" }"""
            open("Statement")
            listOf("1 December 2026 to 30 December 2026", "−Tk 5", "Earned with trips", "−Tk 180", "Tk 105")
                .forEach { see(it) }
            press("Save or send")
            assertTrue("Paid out to you" in share.files.single().second)
        }

    @Test
    fun without_internet_the_known_money_stays_and_earnings_can_be_tried_again() =
        runComposeUiTest {
            open("Payouts")
            server.isOnline = false
            onNodeWithContentDescription("Back").performClick()
            waitForIdle()
            see("Try again")
            press("Payouts")
            see("Tk 180")
        }

    @Test
    fun periods_know_short_months_and_the_new_year() {
        val newYear = LocalDate(2027, 1, 1)
        assertEquals(Days(newYear, newYear), Period.Today.until(newYear))
        assertEquals(Days(LocalDate(2026, 12, 26), newYear), Period.Week.until(newYear))
        assertEquals(Days(newYear, newYear), Period.Month.until(newYear))
        assertEquals(Days(LocalDate(2026, 12, 1), LocalDate(2026, 12, 31)), Period.LastMonth.until(newYear))
        assertEquals(
            Days(LocalDate(2028, 2, 1), LocalDate(2028, 2, 29)),
            Period.LastMonth.until(LocalDate(2028, 3, 31)),
        )
    }

    @Test
    fun nothing_is_asked_for_when_there_is_nothing() {
        val place = Place("p", "bkash", "1", Instant.DISTANT_PAST)
        assertFalse(OwnMoney(places = OwnPlaces(inUse = place)).canAsk)
        assertTrue(OwnMoney(readyPaisa = 1, places = OwnPlaces(inUse = place)).canAsk)
    }
}
