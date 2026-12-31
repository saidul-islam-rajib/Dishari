package platform.app.money

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import platform.app.accident.ShareSheet
import platform.app.account.Problem
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Wrong
import platform.app.looks.payWayIcon
import platform.app.shared.FirstLook
import platform.app.shared.ListLook
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.moment

@Composable
internal fun PaymentsPage(
    book: MoneyBook,
    onOpen: (Receipt) -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current

    Page(
        title = texts.write("app.payments"),
        help = texts.write("app.payments_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        SavedCards(book)
        Receipts(book, onOpen)
    }
}

@Composable
private fun SavedCards(book: MoneyBook) {
    val texts = LocalTexts.current
    val work = rememberWork()
    var cards by remember { mutableStateOf(emptyList<SavedCard>()) }

    LaunchedEffect(Unit) { work.run { cards = book.listCards() } }

    if (cards.isEmpty()) return

    Group(texts.write("app.cards"), help = texts.write("app.cards_help")) {
        RowList(cards) { card ->
            val name = texts.write("app.card_ends", mapOf("digits" to card.lastDigits))

            ListRow(name, lead = { IconBox(payWayIcon(card.way)) }) {
                ActionButton(
                    texts.write("app.card_remove"),
                    { work.start { cards = book.remove(card) } },
                    kind = ButtonKind.Quiet,
                    enabled = !work.isBusy,
                )
            }
        }
        Problem(work)
    }
}

@Composable
private fun Receipts(
    book: MoneyBook,
    onOpen: (Receipt) -> Unit,
) {
    val texts = LocalTexts.current
    val first by book.receipts.collectAsState()
    var later by remember(first) { mutableStateOf(Part<Receipt>()) }
    val work = rememberWork()
    val all = first.items + later.items
    val last = later.takeIf { it.items.isNotEmpty() } ?: first

    LaunchedEffect(Unit) { work.run { book.lookAtReceipts() } }

    Group(texts.write("app.receipts")) {
        ListLook(work, all.isEmpty(), texts.write("app.receipts_none")) { work.start { book.lookAtReceipts() } }
        RowList(all) { receipt ->
            ListRow(
                texts.order(receipt.kind),
                help = texts.moment(receipt.at),
                lead = { IconBox(payWayIcon(receipt.paidWith.orEmpty())) },
                onClick = { onOpen(receipt) },
            ) { Strong(texts.money(receipt.paidPaisa)) }
        }
        if (last.hasMore) {
            ActionButton(
                texts.write("app.show_more"),
                {
                    work.start {
                        val next = book.readReceipts(all.last())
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
internal fun ReceiptPage(
    book: MoneyBook,
    share: ShareSheet,
    known: Receipt?,
    kind: String,
    orderId: String,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    var found by remember { mutableStateOf(known) }
    val look: suspend () -> Unit = { found = book.readReceipt(kind, orderId) }

    LaunchedEffect(Unit) { if (found == null) work.run(look) }

    val receipt = found

    Page(title = texts.write("app.receipt"), back = Action(texts.write("app.back"), onClose)) {
        if (receipt == null) {
            FirstLook(work) { work.start(look) }
            return@Page
        }

        val paper = texts.describe(receipt)
        paper.about.forEach { Help(it) }
        Panel(tone = Tone.Sunk) { paper.lines.forEach { Line(it) } }
        SharePaper(book, share, paper)
    }
}

@Composable
internal fun SharePaper(
    book: MoneyBook,
    share: ShareSheet,
    paper: MoneyPaper,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    var hasFailed by remember { mutableStateOf(false) }

    if (hasFailed) Wrong(texts.write("app.own_data_no_app"))
    ActionButton(
        texts.write("app.paper_share"),
        { work.start { hasFailed = !book.papers.share(paper, share) } },
        Modifier.fillMaxWidth(),
        ButtonKind.Quiet,
        icon = "download",
        enabled = !work.isBusy,
    )
}

internal fun Texts.describe(receipt: Receipt): MoneyPaper {
    val lines =
        listOf(
            "app.receipt_price" to (receipt.pricePaisa ?: 0),
            "app.receipt_discount" to -receipt.discountPaisa,
            "app.receipt_fine_credit" to -receipt.fineCreditPaisa,
            "app.receipt_tip" to receipt.tipPaisa,
            "app.receipt_fines" to receipt.finesPaisa,
        ).filter { (_, paisa) -> paisa != 0L }
            .map { (name, paisa) -> PaperLine(write(name), money(paisa)) }
    val paid =
        PaperLine(
            receipt.paidWith?.let { write("app.receipt_paid_with", mapOf("way" to payWay(it))) }
                ?: write("app.receipt_paid"),
            money(receipt.paidPaisa),
            isSum = true,
        )
    val back = PaperLine(write("app.receipt_back"), money(receipt.backPaisa)).takeIf { receipt.backPaisa > 0 }

    return MoneyPaper(
        "receipt",
        write("app.receipt_title"),
        listOf(
            "${order(receipt.kind)}, ${moment(receipt.at)}",
            write("app.receipt_number", mapOf("number" to receipt.orderId)),
        ),
        lines + paid + listOfNotNull(back),
    )
}
