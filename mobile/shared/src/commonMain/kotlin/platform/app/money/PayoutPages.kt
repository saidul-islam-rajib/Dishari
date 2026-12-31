package platform.app.money

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.KeyboardType
import platform.app.account.Problem
import platform.app.looks.Symbol
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Badge
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Figure
import platform.app.looks.parts.Figures
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Tiles
import platform.app.looks.parts.Tone
import platform.app.looks.payWayIcon
import platform.app.shared.FirstLook
import platform.app.shared.Work
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.moment

private val PayoutState.tone: Tone
    get() =
        when (this) {
            PayoutState.Approval -> Tone.Warn
            PayoutState.Sending -> Tone.Info
            PayoutState.Sent -> Tone.Good
            PayoutState.Refused -> Tone.Bad
            PayoutState.Stopped -> Tone.Sunk
        }

private fun Texts.place(
    way: String,
    digits: String,
): String = write("app.place_named", mapOf("way" to payWay(way), "digits" to digits))

@Composable
internal fun PayoutsPage(
    book: MoneyBook,
    onPlace: () -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val money by book.own.collectAsState()
    val work = rememberWork()

    LaunchedEffect(Unit) { work.run { book.lookAtOwn() } }

    Page(
        title = texts.write("app.payouts"),
        help = texts.write("app.payouts_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        if (money == OwnMoney() && (work.isBusy || work.refusal != null)) {
            FirstLook(work) { work.start { book.lookAtOwn() } }
            return@Page
        }
        Figures(listOf(Figure(texts.money(money.readyPaisa), texts.write("app.payout_ready"))))
        if (money.feesPaisa > 0 || money.finesPaisa > 0) {
            Panel(tone = Tone.Sunk) {
                Line("app.payout_owed", texts.money(money.owedPaisa))
                if (money.feesPaisa > 0) Line("app.payout_fees", texts.money(-money.feesPaisa))
                if (money.finesPaisa > 0) Line("app.payout_fines", texts.money(-money.finesPaisa))
                Line("app.payout_sum", texts.money(money.readyPaisa), isSum = true)
            }
        }
        Problem(work)
        ActionButton(
            texts.write("app.payout_ask"),
            { work.start { book.askPayout() } },
            Modifier.fillMaxWidth(),
            enabled = money.canAsk && !work.isBusy,
        )
        if (!money.canAsk) Help(texts.explain(money))
        OwnPlace(book, money, work, onPlace)
        Payouts(book, money.payouts)
    }
}

private fun Texts.explain(money: OwnMoney): String =
    when {
        money.isOnItsWay -> write("app.payout_wait_sending")
        money.places.inUse == null && money.places.waiting != null -> write("app.payout_wait_place")
        money.places.inUse == null -> write("app.payout_wait_no_place")
        else -> write("app.payout_wait_little", mapOf("amount" to money(money.leastPaisa)))
    }

@Composable
private fun OwnPlace(
    book: MoneyBook,
    money: OwnMoney,
    work: Work,
    onPlace: () -> Unit,
) {
    val texts = LocalTexts.current
    val (inUse, waiting, ending) = money.places

    Group(texts.write("app.place")) {
        if (inUse == null && waiting == null && ending != null) {
            Notice(texts.write("app.place_end.$ending"), tone = Tone.Warn, icon = "triangle-alert")
        }
        listOfNotNull(inUse, waiting).forEach { place ->
            ListRow(
                texts.place(place.way, place.lastDigits),
                help =
                    if (place == waiting) {
                        texts.write("app.place_waits", mapOf("moment" to texts.moment(place.usableAt)))
                    } else {
                        texts.write("app.place_in_use")
                    },
                lead = { IconBox(payWayIcon(place.way)) },
            ) {
                ActionButton(
                    texts.write("app.card_remove"),
                    { work.start { book.remove(place) } },
                    kind = ButtonKind.Quiet,
                    enabled = !work.isBusy,
                )
            }
        }
        ActionButton(
            texts.write(if (inUse == null && waiting == null) "app.place_add" else "app.place_change"),
            onPlace,
            Modifier.fillMaxWidth(),
            ButtonKind.Soft,
        )
    }
}

@Composable
private fun Payouts(
    book: MoneyBook,
    first: Part<OwnPayout>,
) {
    val texts = LocalTexts.current
    var later by remember(first) { mutableStateOf(Part<OwnPayout>()) }
    val work = rememberWork()
    val all = first.items + later.items
    val hasMore = if (later.items.isEmpty()) first.hasMore else later.hasMore

    if (all.isEmpty()) return

    Group(texts.write("app.payouts_before")) {
        RowList(all) { payout ->
            val place = payout.way?.let { texts.place(it, payout.lastDigits.orEmpty()) }

            ListRow(
                texts.money(payout.paisa),
                help = listOfNotNull(texts.moment(payout.madeAt), place).joinToString("\n"),
            ) { Badge(texts.write("app.payout_state.${payout.state}"), tone = payout.state.tone) }
        }
        Problem(work)
        if (hasMore) {
            ActionButton(
                texts.write("app.show_more"),
                {
                    work.start {
                        val next = book.readPayouts(all.last())
                        later = Part(later.items + next.items, next.hasMore)
                    }
                },
                Modifier.fillMaxWidth(),
                ButtonKind.Quiet,
                enabled = !work.isBusy,
            )
        }
    }
}

@Composable
internal fun PlacePage(
    book: MoneyBook,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val money by book.own.collectAsState()
    val work = rememberWork()
    var key by rememberSaveable { mutableStateOf<String?>(null) }
    var holder by rememberSaveable { mutableStateOf("") }
    var number by rememberSaveable(key) { mutableStateOf("") }
    var fields by remember(key) { mutableStateOf(emptyMap<String, String>()) }
    val way = money.ways.find { it.key == key } ?: money.ways.firstOrNull()

    Page(
        title = texts.write("app.place"),
        help = texts.write("app.place_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        if (way == null) {
            FirstLook(work) { work.start { book.lookAtOwn() } }
            return@Page
        }

        Tiles(
            money.ways,
            way,
            name = { texts.payWay(it.key) },
            picture = { Symbol(payWayIcon(it.key)) },
        ) { key = it.key }
        Entry(
            texts.write(if (way.fields.isEmpty()) "app.place_phone" else "app.place_account"),
            number,
            keyboard = KeyboardType.Number,
        ) { number = it.filter(Char::isDigit) }
        Entry(texts.write("app.place_holder"), holder, help = texts.write("app.place_holder_help")) { holder = it }
        way.fields.forEach { field ->
            Entry(texts.write("app.place_field.$field"), fields[field].orEmpty()) { fields = fields + (field to it) }
        }
        Notice(texts.write("app.place_safety"), tone = Tone.Info, icon = "shield-check")
        Problem(work)
        ActionButton(
            texts.write("app.place_save"),
            {
                work.start {
                    book.addPlace(way, number, holder, fields)
                    onClose()
                }
            },
            Modifier.fillMaxWidth(),
            enabled =
                !work.isBusy && number.isNotBlank() && holder.isNotBlank() &&
                    way.fields.none { fields[it].isNullOrBlank() },
        )
    }
}
