package platform.app.money

import kotlinx.serialization.Serializable
import platform.app.texts.Texts
import kotlin.math.absoluteValue
import kotlin.time.Instant

private const val PAISA_IN_TAKA = 100
private const val PAISA_DIGITS = 2
private const val LAST_GROUP = 3
private const val OTHER_GROUPS = 2

fun writeTaka(paisa: Long): String {
    val all = paisa.absoluteValue
    val taka = (all / PAISA_IN_TAKA).toString()
    val rest = (all % PAISA_IN_TAKA).toString().padStart(PAISA_DIGITS, '0')
    val groups =
        taka
            .dropLast(LAST_GROUP)
            .reversed()
            .chunked(OTHER_GROUPS)
            .map(String::reversed)
            .reversed()
    val whole = (groups + taka.takeLast(LAST_GROUP)).joinToString(",")
    return if (all % PAISA_IN_TAKA == 0L) whole else "$whole.$rest"
}

fun Texts.money(paisa: Long): String =
    write(if (paisa < 0) "app.taka_minus" else "app.taka", mapOf("amount" to writeTaka(paisa)))

private fun Texts.nameOf(
    group: String,
    key: String,
): String = "app.$group.$key".let { if (knows(it)) write(it) else key }

fun Texts.payWay(key: String): String = nameOf("pay_way", key)

fun Texts.order(kind: String): String = nameOf("order", kind)

const val CASH = "cash"

@Serializable
data class Part<T>(
    val items: List<T> = emptyList(),
    val hasMore: Boolean = false,
)

@Serializable
enum class ChargeState {
    Open,
    Paid,
    Expired,
    Withdrawn,
}

@Serializable
data class PayWay(
    val key: String,
    val canSave: Boolean = false,
)

@Serializable
data class BankOrder(
    val holder: String,
    val bank: String,
    val branch: String,
    val number: String,
    val reference: String,
    val until: Instant,
)

@Serializable
data class Charge(
    val kind: String,
    val orderId: String,
    val paisa: Long,
    val state: ChargeState,
    val isWaiting: Boolean = false,
    val hasFailed: Boolean = false,
    val way: String? = null,
    val ways: List<PayWay> = emptyList(),
    val page: String? = null,
    val bank: BankOrder? = null,
)

@Serializable
data class SavedCard(
    val id: String,
    val way: String,
    val lastDigits: String,
)

@Serializable
data class Receipt(
    val kind: String,
    val orderId: String,
    val at: Instant,
    val isCash: Boolean = false,
    val way: String? = null,
    val pricePaisa: Long? = null,
    val discountPaisa: Long = 0,
    val fineCreditPaisa: Long = 0,
    val tipPaisa: Long = 0,
    val finesPaisa: Long = 0,
    val paidPaisa: Long = 0,
    val backPaisa: Long = 0,
) {
    val paidWith: String? get() = if (isCash) CASH else way
}
