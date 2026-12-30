package platform.app.money

import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.platform.LocalWindowInfo
import kotlinx.coroutines.delay
import platform.app.Parts
import platform.app.account.Problem
import platform.app.connection.ServerRefusal
import platform.app.looks.Symbol
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Figure
import platform.app.looks.parts.Figures
import platform.app.looks.parts.Group
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Help
import platform.app.looks.parts.Notice
import platform.app.looks.parts.OptionList
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.SwitchRow
import platform.app.looks.parts.Tiles
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.looks.payWayIcon
import platform.app.shared.Waits
import platform.app.shared.Work
import platform.app.shared.rememberWork
import platform.app.support.tryOpen
import platform.app.texts.LocalTexts
import platform.app.texts.moment
import kotlin.time.Duration.Companion.seconds

private class OpenedPage(
    val address: String,
    val way: String,
)

@Composable
fun PayPage(
    parts: Parts,
    kind: String,
    orderId: String,
    onReceipt: (String, String) -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val book = parts.money
    val links = LocalUriHandler.current
    val isSeen = LocalWindowInfo.current.isWindowFocused
    val work = rememberWork()
    var charge by remember { mutableStateOf<Charge?>(null) }
    var address by rememberSaveable { mutableStateOf<String?>(null) }
    var way by rememberSaveable { mutableStateOf<String?>(null) }
    val opened = address?.let { OpenedPage(it, way.orEmpty()) }
    val isPending = charge?.let { it.state == ChargeState.Open && (it.isWaiting || opened != null) } == true
    val look: suspend () -> Unit = {
        charge = book.look(kind, orderId).also { if (it.isWaiting || it.hasFailed) address = null }
    }

    LaunchedEffect(Unit) { work.run(look) }
    LaunchedEffect(isPending, isSeen) {
        val waits = Waits(parts.app.retrySeconds.seconds)

        while (isPending) {
            delay(waits.next())
            try {
                look()
            } catch (_: ServerRefusal) {
            }
        }
    }

    val shown = charge

    Page(
        title = texts.write("app.pay"),
        back = Action(texts.write("app.back"), onClose),
        foot =
            if (shown == null || shown.state != ChargeState.Open) {
                {
                    if (shown?.state == ChargeState.Paid) {
                        ActionButton(
                            texts.write("app.receipt"),
                            { onReceipt(kind, orderId) },
                            Modifier.fillMaxWidth(),
                            ButtonKind.Quiet,
                        )
                    }
                    if (shown != null) ActionButton(texts.write("app.pay_done"), onClose, Modifier.fillMaxWidth())
                }
            } else {
                null
            },
    ) {
        if (shown == null) {
            FirstLook(work) { work.start(look) }
            return@Page
        }

        Figures(listOf(Figure(texts.money(shown.paisa), texts.order(shown.kind))))

        when {
            shown.state != ChargeState.Open -> {
                Ended(shown.state)
            }

            shown.isWaiting -> {
                Panel(tone = Tone.Info) {
                    GroupTitle(texts.write("app.pay_waiting"))
                    Words(texts.write("app.pay_waiting_help"))
                }
                Problem(work)
                LookAgain(work, look)
            }

            opened != null -> {
                Panel(tone = Tone.Info) {
                    GroupTitle(texts.write("app.pay_finish", mapOf("way" to texts.payWay(opened.way))))
                    Words(texts.write("app.pay_finish_help"))
                }
                Problem(work)
                ActionButton(
                    texts.write("app.pay_open_again"),
                    { links.tryOpen(opened.address) },
                    Modifier.fillMaxWidth(),
                )
                LookAgain(work, look)
                ActionButton(
                    texts.write("app.pay_other_way"),
                    { address = null },
                    Modifier.fillMaxWidth(),
                    ButtonKind.Plain,
                )
            }

            else -> {
                if (shown.hasFailed) {
                    Notice(texts.write("app.pay_failed"), tone = Tone.Bad, icon = "circle-alert")
                }
                shown.bank?.let { Transfer(it) }
                ChooseWay(book, shown, way, { way = it }, work) { used, next ->
                    way = used.key
                    charge = next
                    address = next.page
                    next.page?.let(links::tryOpen)
                }
            }
        }
    }
}

@Composable
internal fun FirstLook(
    work: Work,
    onAgain: () -> Unit,
) {
    val texts = LocalTexts.current

    if (work.problems.isEmpty()) {
        Help(texts.write("app.loading"))
    } else {
        Problem(work)
        ActionButton(texts.write("app.try_again"), onAgain, Modifier, ButtonKind.Quiet)
    }
}

@Composable
private fun LookAgain(
    work: Work,
    look: suspend () -> Unit,
) = ActionButton(
    LocalTexts.current.write("app.pay_look_again"),
    { work.start(look) },
    Modifier.fillMaxWidth(),
    ButtonKind.Quiet,
    enabled = !work.isBusy,
)

@Composable
private fun Ended(state: ChargeState) {
    val texts = LocalTexts.current

    if (state == ChargeState.Paid) {
        Panel(tone = Tone.Good) {
            GroupTitle(texts.write("app.pay_paid"))
            Words(texts.write("app.pay_paid_help"))
        }
    } else {
        Notice(texts.write("app.pay_${state.name.lowercase()}"), tone = Tone.Warn, icon = "clock")
    }
}

@Composable
private fun Transfer(order: BankOrder) {
    val texts = LocalTexts.current

    Group(texts.write("app.pay_transfer"), help = texts.write("app.pay_transfer_help")) {
        SelectionContainer {
            Panel(tone = Tone.Sunk) {
                Line("app.bank_code", order.reference, isSum = true)
                Line("app.bank_holder", order.holder)
                Line("app.bank_number", order.number)
                Line("app.bank_name", order.bank)
                Line("app.bank_branch", order.branch)
            }
        }
        Help(texts.write("app.pay_transfer_until", mapOf("moment" to texts.moment(order.until))))
    }
}

@Composable
private fun ColumnScope.ChooseWay(
    book: MoneyBook,
    charge: Charge,
    chosen: String?,
    onChoose: (String) -> Unit,
    work: Work,
    onStarted: (PayWay, Charge) -> Unit,
) {
    val texts = LocalTexts.current
    val way = charge.ways.find { it.key == chosen } ?: charge.ways.firstOrNull()

    if (way == null) {
        Notice(texts.write("app.pay_no_way"), tone = Tone.Warn, icon = "triangle-alert")
        return
    }

    var cards by remember { mutableStateOf(emptyList<SavedCard>()) }
    var card by remember(way.key) { mutableStateOf<SavedCard?>(null) }
    var keepsCard by remember(way.key) { mutableStateOf(false) }

    LaunchedEffect(way.canSave) {
        if (way.canSave) {
            try {
                cards = book.listCards()
            } catch (_: ServerRefusal) {
            }
        }
    }

    Group(texts.write("app.pay_with")) {
        Tiles(
            charge.ways,
            way,
            name = { texts.payWay(it.key) },
            picture = { Symbol(payWayIcon(it.key)) },
        ) { onChoose(it.key) }
        Help(texts.write("app.pay_way_help.${if (texts.knows("app.pay_way_help.${way.key}")) way.key else "other"}"))
    }

    if (way.canSave) {
        val own = cards.filter { it.way == way.key }

        if (own.isNotEmpty()) {
            OptionList(
                own.map { texts.write("app.card_ends", mapOf("digits" to it.lastDigits)) } +
                    texts.write("app.card_other"),
                if (card == null) own.size else own.indexOf(card),
            ) { card = own.getOrNull(it) }
        }
        if (card == null) {
            SwitchRow(texts.write("app.card_keep"), keepsCard, help = texts.write("app.card_keep_help")) {
                keepsCard = it
            }
        }
    }

    Problem(work)
    ActionButton(
        texts.write("app.pay_now", mapOf("amount" to texts.money(charge.paisa), "way" to texts.payWay(way.key))),
        { work.start { onStarted(way, book.pay(charge, way, keepsCard, card)) } },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy,
    )
}
