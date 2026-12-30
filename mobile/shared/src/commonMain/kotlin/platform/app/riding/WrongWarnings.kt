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
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.reporting.BLOCKED
import platform.app.reporting.EVIDENCE
import platform.app.reporting.FINAL
import platform.app.shared.Waits
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

@Serializable
data class GivenWarning(
    val type: String,
    val dangers: Set<String>,
    val at: Instant,
    val isWrong: Boolean = false,
    val isRight: Boolean = false,
)

@Serializable
data class WrongWarning(
    val holeId: String,
    val warnedAt: Instant,
)

@Serializable
data class WarningNotes(
    val given: List<GivenWarning> = emptyList(),
    val waiting: List<WrongWarning> = emptyList(),
)

class WrongWarnings(
    storage: Storage,
    private val session: Session,
    private val retrySeconds: Int,
    private val oldestDays: Int,
    private val clock: Clock = Clock.System,
) {
    private val saved = Saved(storage, "given-warnings", WarningNotes.serializer())
    private val current = MutableStateFlow(saved.read() ?: WarningNotes())

    val notes: StateFlow<WarningNotes> = current.asStateFlow()

    fun now(): Instant = clock.now()

    fun begin() = keep(current.value.copy(given = emptyList()))

    fun note(warning: Warning) {
        val given = current.value.given
        if (given.any { it.dangers == warning.dangers }) return
        keep(
            current.value.copy(
                given = (given + GivenWarning(warning.type, warning.dangers, now())).takeLast(MOST_GIVEN),
            ),
        )
    }

    fun recent(): List<GivenWarning> =
        current.value.given
            .filter { it.at > now() - oldestDays.days }
            .reversed()

    fun callRight(warning: GivenWarning) =
        keep(
            current.value.copy(
                given = current.value.given.map { if (it == warning && !it.isWrong) it.copy(isRight = true) else it },
            ),
        )

    fun callWrong(warning: GivenWarning) {
        val notes = current.value
        if (notes.given.none { it == warning && !it.isWrong }) return
        keep(
            WarningNotes(
                given = notes.given.map { if (it == warning) it.copy(isWrong = true) else it },
                waiting = notes.waiting + warning.dangers.map { WrongWarning(it, warning.at) },
            ),
        )
    }

    suspend fun keepSent() =
        combine(current, session.state) { notes, session ->
            notes.waiting.firstOrNull().takeIf { session.isSignedIn }
        }.distinctUntilChanged().collectLatest { next -> next?.let { send(it) } }

    private suspend fun send(warning: WrongWarning) {
        val waits = Waits(retrySeconds.seconds)
        while (!trySend(warning)) delay(waits.next())
        keep(current.value.copy(waiting = current.value.waiting - warning))
    }

    private suspend fun trySend(warning: WrongWarning): Boolean =
        try {
            session.send("warnings/wrong", EVIDENCE) { json(warning) }
            true
        } catch (refusal: ServerRefusal) {
            refusal.status in FINAL || refusal.has(BLOCKED)
        }

    private fun keep(next: WarningNotes) {
        current.value = next

        try {
            saved.write(next)
        } catch (_: IOException) {
        }
    }

    private companion object {
        const val MOST_GIVEN = 50
    }
}
