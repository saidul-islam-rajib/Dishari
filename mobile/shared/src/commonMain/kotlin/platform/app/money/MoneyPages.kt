package platform.app.money

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import platform.app.Device
import platform.app.Parts
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.texts.LocalTexts

enum class MoneyPart(
    val icon: String,
) {
    Payments("wallet"),
}

@Composable
fun MoneyRows(onOpen: (MoneyPart) -> Unit) {
    val texts = LocalTexts.current

    ListRow(
        texts.write("app.payments"),
        help = texts.write("app.payments_row_help"),
        lead = { IconBox(MoneyPart.Payments.icon) },
        onClick = { onOpen(MoneyPart.Payments) },
    )
}

@Composable
fun MoneyPages(
    device: Device,
    parts: Parts,
    part: MoneyPart,
    onClose: () -> Unit,
) {
    var receipt by rememberSaveable { mutableStateOf<List<String>?>(null) }

    receipt?.let { (kind, orderId) ->
        val known =
            parts.money.receipts.value.items
                .find { it.kind == kind && it.orderId == orderId }
        ReceiptPage(parts.money, device.share, known, kind, orderId) { receipt = null }
        return
    }

    when (part) {
        MoneyPart.Payments -> PaymentsPage(parts.money, { receipt = listOf(it.kind, it.orderId) }, onClose)
    }
}
