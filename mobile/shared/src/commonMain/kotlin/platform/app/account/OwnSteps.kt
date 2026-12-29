package platform.app.account

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.serialization.Serializable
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
) {
    val name: String get() = "app.step.$kind".let { if (kind == "Suspension") "$it.$scope" else it }

    fun hoursLeft(now: Instant): Int? =
        endsAt?.let { ceil((it - now).toDouble(DurationUnit.HOURS)).toInt().coerceAtLeast(1) }
}

class OwnSteps(
    private val session: Session,
    private val clock: Clock = Clock.System,
) {
    private val current = MutableStateFlow<List<OwnStep>>(emptyList())

    val all: StateFlow<List<OwnStep>> = current.asStateFlow()

    fun now(): Instant = clock.now()

    suspend fun read() {
        current.value = session.send(MISUSE, EVIDENCE).read()
    }
}
