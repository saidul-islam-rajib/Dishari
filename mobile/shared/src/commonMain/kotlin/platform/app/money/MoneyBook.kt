package platform.app.money

import io.ktor.client.request.HttpRequestBuilder
import io.ktor.client.request.parameter
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.launch
import kotlinx.serialization.Serializable
import platform.app.account.AccountCopy
import platform.app.account.Session
import platform.app.connection.json
import platform.app.connection.read
import platform.app.files.AppFiles
import platform.app.reporting.ShotFolder
import platform.app.storage.Saved
import platform.app.storage.Storage

private const val PAYMENTS = "payments"
private const val RECEIPTS = "receipts"
private const val CARDS = "cards"
private const val PAYOUTS = "payouts"
private const val PLACES = "payout-places"
private const val FEES = "fees-owed"
private const val EARNINGS = "earnings"
private const val STATEMENT = "statement"

@Serializable
private class NoDetails

@Serializable
private data class PayOrder(
    val kind: String,
    val orderId: String,
    val way: String,
    val keepsCard: Boolean,
    val savedCard: String?,
)

@Serializable
private data class OneThing(
    val id: String,
)

@Serializable
private data class NewPlace(
    val way: String,
    val number: String,
    val holder: String,
    val fields: Map<String, String>,
)

class MoneyBook(
    safeStorage: Storage,
    private val session: Session,
    folder: ShotFolder,
    files: AppFiles,
    retrySeconds: Int,
) {
    private val receiptCopy =
        AccountCopy(
            Saved(safeStorage, RECEIPTS, Part.serializer(Receipt.serializer())),
            Part(),
            session,
            retrySeconds,
        ) { session.send(RECEIPTS, PAYMENTS).read() }

    val receipts: StateFlow<Part<Receipt>> = receiptCopy.now

    private val ownCopy =
        AccountCopy(
            Saved(safeStorage, "own-money", OwnMoney.serializer()),
            OwnMoney(),
            session,
            retrySeconds,
        ) { session.send(PAYOUTS, PAYMENTS).read() }

    val own: StateFlow<OwnMoney> = ownCopy.now

    val papers = MoneyPapers(folder, files)

    suspend fun keepForOwner() =
        coroutineScope {
            launch { receiptCopy.keepForOwner() }
            launch { ownCopy.keepForOwner() }
        }

    suspend fun lookAtReceipts() = receiptCopy.refresh()

    suspend fun readReceipts(before: Receipt): Part<Receipt> =
        session.send(RECEIPTS, PAYMENTS) { parameter("before", before.at) }.read()

    suspend fun readReceipt(
        kind: String,
        orderId: String,
    ): Receipt = session.send("$RECEIPTS/$kind/$orderId", PAYMENTS).read()

    suspend fun look(
        kind: String,
        orderId: String,
    ): Charge = session.send("charges/$kind/$orderId/look", PAYMENTS) { json(NoDetails()) }.read()

    suspend fun pay(
        charge: Charge,
        way: PayWay,
        keepsCard: Boolean,
        card: SavedCard?,
    ): Charge =
        session
            .send("charges/pay", PAYMENTS) {
                json(PayOrder(charge.kind, charge.orderId, way.key, keepsCard && card == null, card?.id))
            }.read()

    suspend fun listCards(): List<SavedCard> = session.send(CARDS, PAYMENTS).read()

    suspend fun remove(card: SavedCard): List<SavedCard> =
        session.send("$CARDS/remove", PAYMENTS) { json(OneThing(card.id)) }.read()

    suspend fun lookAtOwn() = ownCopy.refresh()

    suspend fun readPayouts(after: OwnPayout): Part<OwnPayout> =
        session.send(PAYOUTS, PAYMENTS) { parameter("after", after.id) }.read<OwnMoney>().payouts

    suspend fun askPayout() = ownCopy.keep(session.send("$PAYOUTS/ask", PAYMENTS) { json(NoDetails()) }.read())

    suspend fun addPlace(
        way: PlaceWay,
        number: String,
        holder: String,
        fields: Map<String, String>,
    ) {
        val written = way.fields.associateWith { fields[it].orEmpty().trim() }
        val places =
            session
                .send(PLACES, PAYMENTS) { json(NewPlace(way.key, number.trim(), holder.trim(), written)) }
                .read<OwnPlaces>()
        ownCopy.keep(own.value.copy(places = places))
    }

    suspend fun remove(place: Place) {
        val places = session.send("$PLACES/remove", PAYMENTS) { json(OneThing(place.id)) }.read<OwnPlaces>()
        ownCopy.keep(own.value.copy(places = places))
    }

    suspend fun readFees(): FeesOwed = session.send(FEES, PAYMENTS).read()

    suspend fun payFees(): Charge = session.send("$FEES/pay", PAYMENTS) { json(NoDetails()) }.read()

    suspend fun readEarnings(days: Days): Earnings = session.send(EARNINGS, PAYMENTS) { choose(days) }.read()

    suspend fun readOrders(
        days: Days,
        after: EarnedOrder? = null,
    ): Part<EarnedOrder> =
        session
            .send("$EARNINGS/orders", PAYMENTS) {
                choose(days)
                after?.let { parameter("after", it.orderId) }
            }.read()

    suspend fun readStatement(days: Days): Statement = session.send(STATEMENT, PAYMENTS) { choose(days) }.read()

    private fun HttpRequestBuilder.choose(days: Days) {
        parameter("from", days.from)
        parameter("to", days.to)
    }
}
