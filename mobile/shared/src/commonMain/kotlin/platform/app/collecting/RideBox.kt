package platform.app.collecting

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.first
import kotlinx.io.IOException
import kotlinx.serialization.Serializable
import platform.app.account.OwnAge
import platform.app.account.Session
import platform.app.connection.Network
import platform.app.connection.NetworkWatch
import platform.app.connection.Problem
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.reporting.EVIDENCE
import platform.app.reporting.FINAL
import platform.app.reporting.FileResult
import platform.app.reporting.FileSender
import platform.app.reporting.LaterSending
import platform.app.reporting.SendRules
import platform.app.reporting.SendState
import platform.app.reporting.ShotFolder
import platform.app.reporting.WaitingFile
import platform.app.shared.Waits
import kotlin.time.Clock
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

@Serializable
data class SentPart(
    val uploadId: String,
    val startedMs: Long,
    val endedMs: Long,
)

@Serializable
data class SentPoint(
    val atMs: Long,
    val latitude: Double,
    val longitude: Double,
    val accuracyMetres: Double,
    val speed: Double?,
    val direction: Int?,
    val pretended: Boolean,
)

@Serializable
data class SentBump(
    val atMs: Long,
    val speed: Double,
    val strength: Double,
    val startsDown: Boolean,
    val shape: List<Double>,
)

@Serializable
data class SentRide(
    val id: String,
    val startedAt: Instant,
    val endedAt: Instant,
    val phoneTime: Instant,
    val parts: List<SentPart>,
    val points: List<SentPoint>,
    val bumps: List<SentBump>,
)

class RideBox(
    private val shelf: RideShelf,
    private val session: Session,
    private val sender: FileSender,
    private val age: OwnAge,
    private val network: NetworkWatch,
    private val later: LaterSending,
    private val rules: SendRules,
    private val now: () -> Instant = Clock.System::now,
) {
    private val kept = MutableStateFlow(emptyList<RideNotes>())
    private val refused = MutableStateFlow<List<Problem>>(emptyList())
    private val current = MutableStateFlow(SendState())

    val waiting: StateFlow<List<RideNotes>> = kept.asStateFlow()

    val problems: StateFlow<List<Problem>> = refused.asStateFlow()

    val state: StateFlow<SendState> = current.asStateFlow()

    val isDone: Boolean get() = kept.value.isEmpty()

    fun look() {
        val oldest = now() - rules.oldestDays.days
        val (useless, useful) = shelf.finished().partition { it.startedAt < oldest }
        useless.forEach { shelf.remove(it.id) }
        kept.value = useful
    }

    suspend fun keepSent() =
        try {
            keepSending()
        } finally {
            current.value = SendState()
        }

    private suspend fun keepSending() =
        combine(kept, session.state, network.state) { rides, session, network ->
            val next = rides.firstOrNull { it.isOf(session.account?.id) }.takeIf { session.isSignedIn }
            if (next == null) later.rest() else later.ask(onFreeNetworkOnly = true)
            next?.id?.takeIf { network == Network.Free }
        }.distinctUntilChanged().collectLatest { id ->
            current.value = SendState(isResting = id == null)
            shelf.finished().find { it.id == id }?.let { send(it) }
        }

    private suspend fun send(ride: RideNotes) {
        refused.value = emptyList()
        val partBytes = ride.partBytes ?: readRecord(ride)?.let { sendRecord(ride, it) }

        if (partBytes != null) {
            ride.parts.filterNot { it.isSent }.forEach { sendPart(ride, it, partBytes) }
        }
        shelf.remove(ride.id)
        look()
    }

    private fun readRecord(ride: RideNotes): RideRecord? =
        try {
            shelf.read(ride)
        } catch (_: IOException) {
            null
        }

    private suspend fun sendRecord(
        ride: RideNotes,
        record: RideRecord,
    ): Int? {
        val waits = Waits(rules.retrySeconds.seconds)
        val partBytes = rules.findPartBytes()

        while (true) {
            try {
                if (session.state.value.account == null) session.readAccount()
                session.send("rides", EVIDENCE) { json(record.toSent(ride, now())) }
                shelf.change(ride.id) { it.copy(partBytes = partBytes) }
                return partBytes
            } catch (refusal: ServerRefusal) {
                if (refusal.status in FINAL) {
                    refused.value = refusal.problems
                    return null
                }
                rest(SendState(isResting = true), waits)
            }
        }
    }

    private suspend fun sendPart(
        ride: RideNotes,
        part: FilmPart,
        partBytes: Int,
    ) {
        val waits = Waits(rules.retrySeconds.seconds)
        val folder = ShotFolder(shelf.find(ride.id))
        val file = WaitingFile(part.file, ride.startedAt, partBytes, ride.owner, part.id)

        while (true) {
            when (val result = sender.send(file, folder)) {
                FileResult.Sent -> {
                    return finish(ride, part, folder)
                }

                is FileResult.Lost -> {
                    result.problem?.let { refused.value = listOf(it) }
                    return finish(ride, part, folder)
                }

                is FileResult.NeedsPerson -> {
                    current.value = SendState(isResting = true, needsPerson = true, hold = result.problem)
                    age.state.first { it?.isReady == true }
                    current.value = SendState()
                }

                is FileResult.Later -> {
                    current.value = SendState(isResting = true, hold = result.problem)
                    delay(result.after ?: waits.next())
                    current.value = SendState()
                }
            }
        }
    }

    private fun finish(
        ride: RideNotes,
        part: FilmPart,
        folder: ShotFolder,
    ) {
        shelf.change(ride.id) { notes ->
            notes.copy(parts = notes.parts.map { if (it.file == part.file) it.copy(isSent = true) else it })
        }
        folder.delete(part.file)
    }

    private suspend fun rest(
        state: SendState,
        waits: Waits,
    ) {
        current.value = state
        delay(waits.next())
        current.value = SendState()
    }

    private fun RideNotes.isOf(person: String?) = owner == null || person == null || owner == person
}

private fun RideRecord.toSent(
    ride: RideNotes,
    now: Instant,
) = SentRide(
    id = ride.id,
    startedAt = ride.startedAt,
    endedAt = ride.endedAt ?: ride.startedAt,
    phoneTime = now,
    parts = ride.parts.mapNotNull { part -> part.endedMs?.let { SentPart(part.id, part.startedMs, it) } },
    points = points,
    bumps = bumps.map { SentBump(it.atMs, it.speed, it.strength, it.startsDown, it.shape) },
)
