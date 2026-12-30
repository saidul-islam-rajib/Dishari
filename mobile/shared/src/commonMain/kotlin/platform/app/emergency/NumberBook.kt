package platform.app.emergency

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.io.IOException
import kotlinx.serialization.Serializable
import kotlinx.serialization.builtins.ListSerializer
import platform.app.connection.Server
import platform.app.connection.ServerRefusal
import platform.app.connection.read
import platform.app.settings.SettingValues
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

const val SUPPORT = "support"

private const val ROAD_OFFICE = "RoadOffice"
private const val CLOCK_LETTERS = 5

@Serializable
data class OpenHours(
    val from: String,
    val to: String,
) {
    val opens: String get() = from.take(CLOCK_LETTERS)
    val closes: String get() = to.take(CLOCK_LETTERS)
}

@Serializable
data class OfficeNumber(
    val id: String,
    val kind: String,
    val office: String,
    val number: String,
    val hours: OpenHours? = null,
    val checkedAt: Instant,
    val roads: List<String> = emptyList(),
) {
    fun daysSinceCheck(now: Instant): Int = (now - checkedAt).inWholeDays.toInt().coerceAtLeast(0)
}

fun List<OfficeNumber>.officesFor(road: String?): List<OfficeNumber> {
    val offices = filter { it.kind == ROAD_OFFICE }
    val named = offices.filter { office -> road != null && office.roads.any { it.equals(road, ignoreCase = true) } }
    return named.ifEmpty { offices.filter { it.roads.isEmpty() } }
}

class NumberBook(
    storage: Storage,
    private val server: Server,
    private val settings: StateFlow<SettingValues>,
    private val retrySeconds: Int,
    private val clock: Clock = Clock.System,
) {
    private val saved = Saved(storage, "emergency-numbers", ListSerializer(OfficeNumber.serializer()))
    private val current = MutableStateFlow(saved.read().orEmpty())

    val offices: StateFlow<List<OfficeNumber>> = current.asStateFlow()

    fun now(): Instant = clock.now()

    suspend fun refresh() {
        val next: List<OfficeNumber> = server.send(SUPPORT, "numbers").read()

        if (next != current.value) {
            current.value = next

            try {
                saved.write(next)
            } catch (_: IOException) {
            }
        }
    }

    suspend fun keepFresh() {
        while (true) {
            val isRead =
                try {
                    refresh()
                    true
                } catch (_: ServerRefusal) {
                    false
                }

            delay((if (isRead) settings.value.wholeNumber("apps.refresh_seconds") else retrySeconds).seconds)
        }
    }
}
