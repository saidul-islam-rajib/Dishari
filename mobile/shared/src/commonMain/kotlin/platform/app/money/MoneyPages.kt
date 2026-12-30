package platform.app.money

import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import platform.app.Device
import platform.app.Parts
import platform.app.accident.toDay
import platform.app.joining.RiderBook
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.texts.LocalTexts
import kotlin.time.Clock

enum class MoneyPart(
    val icon: String,
) {
    Earnings("chart-column"),
    Payments("wallet"),
}

internal enum class MoneyStep(
    val key: String,
    val icon: String?,
) {
    Payouts("payouts", "banknote"),
    Orders("earned_orders", "list-checks"),
    Fees("fees", "scale"),
    Statement("statement", "file-text"),
    Place("place", null),
}

private data class Shown(
    val kind: String,
    val orderId: String,
)

@Composable
fun MoneyRows(
    joining: RiderBook,
    onOpen: (MoneyPart) -> Unit,
) {
    val texts = LocalTexts.current
    val answer by joining.rider.collectAsState()

    MoneyPart.entries
        .filter { it == MoneyPart.Payments || answer.rider != null }
        .forEach { part ->
            val name = "app.${part.name.lowercase()}"

            ListRow(
                texts.write(name),
                help = texts.write("${name}_row_help"),
                lead = { IconBox(part.icon) },
                onClick = { onOpen(part) },
            )
        }
}

@Composable
fun MoneyPages(
    device: Device,
    parts: Parts,
    part: MoneyPart,
    onClose: () -> Unit,
) {
    val book = parts.money
    var receipt by rememberSaveable { mutableStateOf<List<String>?>(null) }
    var charge by rememberSaveable { mutableStateOf<List<String>?>(null) }
    var step by rememberSaveable { mutableStateOf<MoneyStep?>(null) }
    val today = remember { Clock.System.now().toDay() }
    val open = receipt?.toShown()
    val pay = charge?.toShown()
    val back = { step = null }

    when {
        open != null -> {
            val known =
                book.receipts.value.items
                    .find { it.kind == open.kind && it.orderId == open.orderId }
            ReceiptPage(book, device.share, known, open.kind, open.orderId) { receipt = null }
        }

        pay != null -> {
            PayPage(parts, pay.kind, pay.orderId, { kind, id -> receipt = listOf(kind, id) }) { charge = null }
        }

        part == MoneyPart.Payments -> {
            PaymentsPage(book, { receipt = listOf(it.kind, it.orderId) }, onClose)
        }

        else -> {
            when (step) {
                null -> EarningsPage(book, today, { step = it }, onClose)
                MoneyStep.Payouts -> PayoutsPage(book, { step = MoneyStep.Place }, back)
                MoneyStep.Place -> PlacePage(book) { step = MoneyStep.Payouts }
                MoneyStep.Orders -> OrdersPage(book, today, back)
                MoneyStep.Statement -> StatementPage(book, device.share, today, back)
                MoneyStep.Fees -> FeesPage(book, { charge = listOf(it.kind, it.orderId) }, back)
            }
        }
    }
}

private fun List<String>.toShown() = Shown(first(), last())
