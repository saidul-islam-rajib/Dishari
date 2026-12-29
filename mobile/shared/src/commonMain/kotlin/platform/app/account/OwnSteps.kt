package platform.app.account

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.serialization.Serializable
import platform.app.connection.json
import platform.app.connection.read
import platform.app.reporting.EVIDENCE
import kotlin.math.ceil
import kotlin.time.Clock
import kotlin.time.DurationUnit
import kotlin.time.Instant

private const val MISUSE = "misuse"

@Serializable
data class OwnStep(
    val id: String,
    val kind: String,
    val scope: String,
    val reason: String,
    val endsAt: Instant? = null,
    val askedAt: Instant? = null,
    val reply: String? = null,
    val lifted: Boolean = false,
) {
    val name: String get() = "app.step.$kind".let { if (kind == "Suspension") "$it.$scope" else it }

    fun hoursLeft(now: Instant): Int? =
        endsAt?.let { ceil((it - now).toDouble(DurationUnit.HOURS)).toInt().coerceAtLeast(1) }
}

@Serializable
private data class StepQuestion(
    val id: String,
    val text: String,
)

class OwnSteps(
    private val session: Session,
    private val clock: Clock = Clock.System,
) {
    private val current = MutableStateFlow<List<OwnStep>>(emptyList())

    val all: StateFlow<List<OwnStep>> = current.asStateFlow()

    fun now(): Instant = clock.now()

    suspend fun ask(
        step: OwnStep,
        text: String,
    ) {
        val asked = session.send("$MISUSE/ask", EVIDENCE) { json(StepQuestion(step.id, text.trim())) }.read<OwnStep>()
        current.value = current.value.map { if (it.id == asked.id) asked else it }
    }

    suspend fun read() {
        current.value = session.send(MISUSE, EVIDENCE).read()
    }
}
