package platform.app.money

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

    val papers = MoneyPapers(folder, files)

    suspend fun keepForOwner() =
        coroutineScope {
            launch { receiptCopy.keepForOwner() }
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
}
