package platform.app.money

import kotlinx.datetime.DateTimeUnit
import kotlinx.datetime.LocalDate
import kotlinx.datetime.minus
import kotlinx.serialization.Serializable
import kotlin.time.Instant

private const val DAYS_OF_A_WEEK = 7

data class Days(
    val from: LocalDate,
    val to: LocalDate,
)

enum class Period {
    Today,
    Week,
    Month,
    LastMonth,
    ;

    fun until(today: LocalDate): Days {
        val first = LocalDate(today.year, today.month, 1)

        return when (this) {
            Today -> Days(today, today)
            Week -> Days(today.minus(DAYS_OF_A_WEEK - 1, DateTimeUnit.DAY), today)
            Month -> Days(first, today)
            LastMonth -> Days(first.minus(1, DateTimeUnit.MONTH), first.minus(1, DateTimeUnit.DAY))
        }
    }
}

@Serializable
data class PlaceWay(
    val key: String,
    val fields: List<String> = emptyList(),
)

@Serializable
data class Place(
    val id: String,
    val way: String,
    val lastDigits: String,
    val usableAt: Instant,
)

@Serializable
enum class PlaceEnd { Replaced, Removed, Refused, Closed }

@Serializable
data class OwnPlaces(
    val inUse: Place? = null,
    val waiting: Place? = null,
    val lastEnding: PlaceEnd? = null,
)

@Serializable
enum class PayoutState { Approval, Sending, Sent, Refused, Stopped }

@Serializable
data class OwnPayout(
    val id: String,
    val paisa: Long,
    val state: PayoutState,
    val way: String? = null,
    val lastDigits: String? = null,
    val madeAt: Instant,
)

@Serializable
data class OwnMoney(
    val owedPaisa: Long = 0,
    val feesPaisa: Long = 0,
    val finesPaisa: Long = 0,
    val readyPaisa: Long = 0,
    val leastPaisa: Long = 0,
    val places: OwnPlaces = OwnPlaces(),
    val ways: List<PlaceWay> = emptyList(),
    val payouts: Part<OwnPayout> = Part(),
) {
    val isOnItsWay: Boolean
        get() = payouts.items.any { it.state == PayoutState.Approval || it.state == PayoutState.Sending }

    val canAsk: Boolean get() = places.inUse != null && readyPaisa >= leastPaisa && readyPaisa > 0 && !isOnItsWay
}

@Serializable
data class FeesOwed(
    val paisa: Long = 0,
    val limitPaisa: Long = 0,
    val isOver: Boolean = false,
)

@Serializable
data class OrderTotals(
    val count: Int = 0,
    val pricePaisa: Long = 0,
    val feePaisa: Long = 0,
    val tipPaisa: Long = 0,
    val cashPaisa: Long = 0,
    val earnedPaisa: Long = 0,
)

@Serializable
data class EarningDay(
    val day: LocalDate,
    val totals: OrderTotals,
)

@Serializable
data class Earnings(
    val totals: OrderTotals = OrderTotals(),
    val notReadyPaisa: Long = 0,
    val days: List<EarningDay> = emptyList(),
)

@Serializable
enum class EarnedState { Ready, WaitsForMoney, BeingChecked, NotReal, PaidOut }

@Serializable
data class EarnedOrder(
    val kind: String,
    val orderId: String,
    val finishedAt: Instant,
    val isCash: Boolean = false,
    val earnedPaisa: Long = 0,
    val state: EarnedState,
)

@Serializable
data class StatementLine(
    val part: String,
    val paisa: Long,
)

@Serializable
data class Statement(
    val from: LocalDate,
    val to: LocalDate,
    val startPaisa: Long = 0,
    val orders: OrderTotals = OrderTotals(),
    val lines: List<StatementLine> = emptyList(),
    val endPaisa: Long = 0,
    val madeAt: Instant,
)
