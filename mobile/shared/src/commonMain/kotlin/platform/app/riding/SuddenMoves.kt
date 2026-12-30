package platform.app.riding

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.io.IOException
import kotlinx.serialization.Serializable
import platform.app.account.Session
import platform.app.agreements.Answers
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.holemap.Place
import platform.app.reporting.BLOCKED
import platform.app.reporting.EVIDENCE
import platform.app.reporting.FINAL
import platform.app.settings.SettingValues
import platform.app.shared.Waits
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.math.roundToInt
import kotlin.time.Clock
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant
import kotlin.uuid.Uuid

const val SUDDEN_MOVES = "sudden-moves"

@Serializable
data class SuddenMoveMark(
    val id: String,
    val kind: MoveKind,
    val place: Place,
    val direction: Int?,
    val hour: Instant,
)

@Serializable
data class WaitingMoves(
    val all: List<SuddenMoveMark> = emptyList(),
)

class SuddenMoves(
    storage: Storage,
    private val session: Session,
    private val answers: Answers,
    private val settings: StateFlow<SettingValues>,
    private val retrySeconds: Int,
    private val oldestDays: Int,
    private val clock: Clock = Clock.System,
) {
    private val saved = Saved(storage, "sudden-moves", WaitingMoves.serializer())
    private val current = MutableStateFlow(saved.read() ?: WaitingMoves())
    private var finder: SuddenMoveFinder? = null

    val waiting: StateFlow<WaitingMoves> = current.asStateFlow()

    fun begin() {
        val values = settings.value
        finder = if (values.isOn("moves.are_marked")) SuddenMoveFinder(MoveRules.from(values)) else null
    }

    fun finish() {
        finder = null
    }

    fun take(fix: Fix) {
        val move = finder?.take(fix) ?: return
        if (!answers.given.value.isAccepted(SUDDEN_MOVES)) return
        val direction = move.direction?.let { it.roundToInt() % FULL_CIRCLE }
        val hour = clock.now().epochSeconds.let { Instant.fromEpochSeconds(it - it % 1.hours.inWholeSeconds) }
        val mark = SuddenMoveMark(Uuid.random().toString(), move.kind, move.place, direction, hour)
        keep((current.value.all + mark).takeLast(MOST_WAITING))
    }

    suspend fun keepSent() =
        combine(current, answers.given, session.state) { moves, given, session ->
            Triple(moves.all.firstOrNull(), given.isAccepted(SUDDEN_MOVES), session.isSignedIn)
        }.distinctUntilChanged().collectLatest { (next, isAllowed, isSignedIn) ->
            when {
                next == null -> Unit
                !isAllowed -> keep(emptyList())
                next.hour < clock.now() - oldestDays.days -> keep(current.value.all - next)
                isSignedIn -> send(next)
            }
        }

    private suspend fun send(mark: SuddenMoveMark) {
        val waits = Waits(retrySeconds.seconds)
        while (!trySend(mark)) delay(waits.next())
        keep(current.value.all - mark)
    }

    private suspend fun trySend(mark: SuddenMoveMark): Boolean =
        try {
            session.send("sudden-moves", EVIDENCE) { json(mark) }
            true
        } catch (refusal: ServerRefusal) {
            refusal.status in FINAL || refusal.has(BLOCKED)
        }

    private fun keep(marks: List<SuddenMoveMark>) {
        val next = WaitingMoves(marks)
        current.value = next

        try {
            saved.write(next)
        } catch (_: IOException) {
        }
    }

    private companion object {
        const val MOST_WAITING = 50
        const val FULL_CIRCLE = 360
    }
}
