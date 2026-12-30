package platform.app.riding

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.serialization.Serializable
import platform.app.agreements.Answers
import platform.app.connection.AppDetails
import platform.app.connection.PhoneSystem
import platform.app.connection.Server
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.holemap.LIVE
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Duration.Companion.seconds
import kotlin.uuid.Uuid

const val RIDE_COUNTS = "ride-counts"

@Serializable
data class RideReport(
    val id: String,
    val system: String,
    val version: String,
    val phone: String?,
    val vehicle: Vehicle?,
    val seat: Seat,
    val counts: RideCounts,
)

@Serializable
data class WaitingReports(
    val all: List<RideReport> = emptyList(),
)

class RideReports(
    storage: Storage,
    private val server: Server,
    private val answers: Answers,
    private val app: AppDetails,
    private val system: PhoneSystem,
    private val phone: String?,
) {
    private val saved = Saved(storage, "ride-reports", WaitingReports.serializer())
    private val waiting = MutableStateFlow(saved.read() ?: WaitingReports())

    val count: Int get() = waiting.value.all.size

    fun add(
        counts: RideCounts,
        vehicle: Vehicle?,
        seat: Seat,
    ) {
        if (counts.minutes == 0 || !answers.given.value.isAccepted(RIDE_COUNTS)) return
        val report = RideReport(Uuid.random().toString(), system.header, app.version, phone, vehicle, seat, counts)
        keep((waiting.value.all + report).takeLast(MOST_WAITING))
    }

    suspend fun keepSent() =
        combine(waiting, answers.given) { reports, given -> reports.all to given.isAccepted(RIDE_COUNTS) }
            .collectLatest { (reports, isAllowed) ->
                val next = reports.firstOrNull()

                if (!isAllowed) {
                    if (next != null) keep(emptyList())
                } else if (next != null) {
                    while (!trySend(next)) delay(app.retrySeconds.seconds)
                    keep(waiting.value.all - next)
                }
            }

    private suspend fun trySend(report: RideReport): Boolean =
        try {
            server.send(LIVE, "ride-reports") { json(report) }
            true
        } catch (refusal: ServerRefusal) {
            refusal.status in REFUSED
        }

    private fun keep(reports: List<RideReport>) {
        val next = WaitingReports(reports)
        saved.write(next)
        waiting.value = next
    }

    private companion object {
        const val MOST_WAITING = 20
        val REFUSED = setOf(400, 404, 409, 422)
    }
}
