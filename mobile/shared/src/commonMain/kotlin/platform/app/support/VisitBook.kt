package platform.app.support

import io.ktor.client.request.parameter
import kotlinx.coroutines.flow.StateFlow
import kotlinx.serialization.Serializable
import kotlinx.serialization.builtins.ListSerializer
import platform.app.account.AccountCopy
import platform.app.account.Session
import platform.app.connection.json
import platform.app.connection.read
import platform.app.emergency.SUPPORT
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Instant

private const val VISITS = "office-visits"

@Serializable
data class Office(
    val id: String,
    val name: String,
    val address: String,
)

enum class VisitState { Booked, Cancelled, CancelledByOffice, Came, Missed }

@Serializable
data class Visit(
    val id: String,
    val number: Long,
    val office: String,
    val address: String,
    val officeId: String,
    val startsAt: Instant,
    val state: VisitState,
    val about: String? = null,
    val reason: String? = null,
    val canChange: Boolean = false,
)

@Serializable
internal data class VisitAsk(
    val id: String,
    val officeId: String,
    val startsAt: Instant,
    val about: String? = null,
)

class VisitBook(
    safeStorage: Storage,
    private val session: Session,
    retrySeconds: Int,
) {
    private val copy =
        AccountCopy(
            Saved(safeStorage, VISITS, ListSerializer(Visit.serializer())),
            emptyList(),
            session,
            retrySeconds,
        ) { session.send(VISITS, SUPPORT).read() }

    val visits: StateFlow<List<Visit>> = copy.now

    suspend fun keepFresh() = copy.keepFresh()

    suspend fun look() {
        copy.tryRefresh()
    }

    suspend fun listOffices(): List<Office> = session.send("offices", SUPPORT).read()

    suspend fun listTimes(
        officeId: String,
        moved: Visit?,
    ): List<Instant> =
        session.send("offices/$officeId/times", SUPPORT) { moved?.let { parameter("except", it.id) } }.read()

    suspend fun book(
        id: String,
        officeId: String,
        startsAt: Instant,
        about: String,
    ) = change(VISITS, VisitAsk(id, officeId, startsAt, about.trim().ifEmpty { null }))

    suspend fun move(
        visit: Visit,
        officeId: String,
        startsAt: Instant,
    ) = change("$VISITS/move", VisitAsk(visit.id, officeId, startsAt))

    suspend fun cancel(visit: Visit) = keep(session.send("$VISITS/cancel", SUPPORT) { json(OneTalk(visit.id)) }.read())

    private suspend fun change(
        path: String,
        ask: VisitAsk,
    ) = keep(session.send(path, SUPPORT) { json(ask) }.read())

    private fun keep(visit: Visit) =
        copy.keep((visits.value.filterNot { it.id == visit.id } + visit).sortedByDescending { it.startsAt })
}
