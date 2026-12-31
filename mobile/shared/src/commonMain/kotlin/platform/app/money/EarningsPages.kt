package platform.app.money

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import kotlinx.datetime.LocalDate
import platform.app.accident.ShareSheet
import platform.app.account.Problem
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Chips
import platform.app.looks.parts.EmptyPlace
import platform.app.looks.parts.Figure
import platform.app.looks.parts.Figures
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.ProgressLine
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Tone
import platform.app.looks.payWayIcon
import platform.app.shared.FirstLook
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.day
import platform.app.texts.moment

@Composable
internal fun EarningsPage(
    book: MoneyBook,
    today: LocalDate,
    onOpen: (MoneyStep) -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    var period by rememberSaveable { mutableStateOf(Period.Week) }
    var round by remember { mutableStateOf(0) }
    var found by remember(period) { mutableStateOf<Earnings?>(null) }
    val work = rememberWork(period, round)

    LaunchedEffect(period, round) { work.run { found = book.readEarnings(period.until(today)) } }

    Page(title = texts.write("app.earnings"), back = Action(texts.write("app.back"), onClose)) {
        PeriodChips(period) { period = it }
        found?.let { Earned(it) } ?: FirstLook(work) { round++ }
        RowList(MoneyStep.entries.filter { it.icon != null }) { step ->
            ListRow(
                texts.write("app.${step.key}"),
                help = texts.write("app.${step.key}_row_help"),
                lead = { IconBox(step.icon.orEmpty()) },
                onClick = { onOpen(step) },
            )
        }
        found?.days?.takeIf { it.size > 1 }?.let { DayBars(it) }
    }
}

@Composable
internal fun PeriodChips(
    period: Period,
    options: List<Period> = Period.entries,
    onChoose: (Period) -> Unit,
) {
    val texts = LocalTexts.current
    Chips(options, period, { texts.write("app.period.$it") }, onChoose = onChoose)
}

@Composable
private fun Earned(earnings: Earnings) {
    val texts = LocalTexts.current
    val totals = earnings.totals

    Figures(
        listOf(
            Figure(texts.money(totals.earnedPaisa), texts.write("app.you_earned")),
            Figure(totals.count.toString(), texts.write("app.trips_done")),
        ),
    )
    if (totals.count == 0) {
        EmptyPlace(texts.write("app.earnings_none"))
        return
    }
    Panel(tone = Tone.Sunk) {
        Line("app.earned_price", texts.money(totals.pricePaisa))
        Line("app.earned_fee", texts.money(-totals.feePaisa))
        Line("app.earned_tips", texts.money(totals.tipPaisa))
        Line("app.earned_sum", texts.money(totals.earnedPaisa), isSum = true)
        if (totals.cashPaisa > 0) {
            Help(texts.write("app.earned_cash", mapOf("amount" to texts.money(totals.cashPaisa))))
        }
    }
    if (earnings.notReadyPaisa > 0) {
        Notice(
            texts.write("app.earned_later", mapOf("amount" to texts.money(earnings.notReadyPaisa))),
            tone = Tone.Info,
            icon = "clock",
        )
    }
}

@Composable
private fun DayBars(days: List<EarningDay>) {
    val texts = LocalTexts.current
    val most = days.maxOf { it.totals.earnedPaisa }.coerceAtLeast(1)

    Group(texts.write("app.earned_days")) {
        days.forEach { (day, totals) ->
            Line(PaperLine(texts.day(day), texts.money(totals.earnedPaisa)))
            ProgressLine(totals.earnedPaisa.coerceAtLeast(0), most)
        }
    }
}

@Composable
internal fun OrdersPage(
    book: MoneyBook,
    today: LocalDate,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    var period by rememberSaveable { mutableStateOf(Period.Week) }
    var found by remember(period) { mutableStateOf(Part<EarnedOrder>()) }
    val work = rememberWork(period)
    val days = period.until(today)
    val look: suspend () -> Unit = {
        val next = book.readOrders(days, found.items.lastOrNull())
        found = Part(found.items + next.items, next.hasMore)
    }

    LaunchedEffect(period) { work.run(look) }

    Page(title = texts.write("app.earned_orders"), back = Action(texts.write("app.back"), onClose)) {
        PeriodChips(period) { period = it }
        RowList(found.items) { order ->
            ListRow(
                texts.order(order.kind),
                help = "${texts.moment(order.finishedAt)}\n${texts.write("app.earned_state.${order.state}")}",
                lead = { IconBox(payWayIcon(if (order.isCash) CASH else "")) },
            ) { Strong(texts.money(order.earnedPaisa)) }
        }
        if (work.problems.isNotEmpty() || found.items.isEmpty()) {
            if (work.isBusy || work.problems.isNotEmpty()) {
                FirstLook(work) { work.start(look) }
            } else {
                EmptyPlace(texts.write("app.earnings_none"))
            }
        } else if (found.hasMore) {
            ActionButton(
                texts.write("app.show_more"),
                { work.start(look) },
                Modifier.fillMaxWidth(),
                ButtonKind.Quiet,
                enabled = !work.isBusy,
            )
        }
    }
}

@Composable
internal fun StatementPage(
    book: MoneyBook,
    share: ShareSheet,
    today: LocalDate,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    var period by rememberSaveable { mutableStateOf(Period.Month) }
    var round by remember { mutableStateOf(0) }
    var found by remember(period) { mutableStateOf<Statement?>(null) }
    val work = rememberWork(period, round)

    LaunchedEffect(period, round) { work.run { found = book.readStatement(period.until(today)) } }

    Page(
        title = texts.write("app.statement"),
        help = texts.write("app.statement_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        PeriodChips(period, listOf(Period.Month, Period.LastMonth)) { period = it }
        val paper = found?.let(texts::describe)

        if (paper == null) {
            FirstLook(work) { round++ }
        } else {
            paper.about.forEach { Help(it) }
            Panel(tone = Tone.Sunk) { paper.lines.forEach { Line(it) } }
            SharePaper(book, share, paper)
        }
    }
}

internal fun Texts.describe(statement: Statement): MoneyPaper {
    val start = PaperLine(write("app.statement_start"), money(statement.startPaisa))
    val end = PaperLine(write("app.statement_end"), money(statement.endPaisa), isSum = true)

    return MoneyPaper(
        "statement",
        write("app.statement_title"),
        listOf(
            write("app.statement_days", mapOf("from" to day(statement.from), "to" to day(statement.to))),
            write("app.statement_trips", mapOf("count" to statement.orders.count)),
            write("app.statement_made", mapOf("moment" to moment(statement.madeAt))),
        ),
        listOf(start) +
            statement.lines.map { PaperLine(write("app.statement_part.${it.part}"), money(it.paisa)) } +
            end,
    )
}

@Composable
internal fun FeesPage(
    book: MoneyBook,
    onPay: (Charge) -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    var fees by remember { mutableStateOf<FeesOwed?>(null) }
    val look: suspend () -> Unit = { fees = book.readFees() }

    LaunchedEffect(Unit) { work.run(look) }

    val owed = fees

    Page(
        title = texts.write("app.fees"),
        help = texts.write("app.fees_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        if (owed == null) {
            FirstLook(work) { work.start(look) }
            return@Page
        }

        Figures(listOf(Figure(texts.money(owed.paisa), texts.write("app.fees_now"))))
        if (owed.paisa <= 0) {
            Notice(texts.write("app.fees_nothing"), icon = "check")
            return@Page
        }
        ProgressLine(owed.paisa.coerceAtMost(owed.limitPaisa), owed.limitPaisa)
        if (owed.isOver) {
            Notice(texts.write("app.fees_over"), tone = Tone.Bad, icon = "triangle-alert")
        } else {
            Help(texts.write("app.fees_limit", mapOf("amount" to texts.money(owed.limitPaisa))))
        }
        Problem(work)
        ActionButton(
            texts.write("app.fees_pay"),
            { work.start { onPay(book.payFees()) } },
            Modifier.fillMaxWidth(),
            enabled = !work.isBusy,
        )
        Help(texts.write("app.fees_by_themselves"))
    }
}
