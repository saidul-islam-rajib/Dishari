package platform.app.emergency

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.update
import kotlinx.io.IOException
import kotlinx.serialization.Serializable
import platform.app.account.Session
import platform.app.connection.Problem
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.connection.read
import platform.app.reporting.FINAL
import platform.app.reporting.LaterSending
import platform.app.settings.SettingValues
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant
import kotlin.uuid.Uuid

private const val ALERTS = "alerts"

enum class AlertSource { Button, Crash }

enum class MessageState { Waiting, Sent, ByPhone, Failed }

@Serializable
data class AlertPlace(
    val latitude: Double,
    val longitude: Double,
    val accuracyMetres: Double,
    val at: Instant,
    val direction: Double? = null,
    val words: String? = null,
)

@Serializable
data class ToldContact(
    val contactId: String,
    val name: String,
    val state: MessageState,
)

@Serializable
private data class NewAlert(
    val id: String,
    val source: AlertSource,
    val raisedAt: Instant,
    val place: AlertPlace?,
    val language: String,
    val toldByPhone: List<String>,
)

@Serializable
private data class ReceivedAlert(
    val messages: List<ToldContact>,
)

@Serializable
data class RaisedAlert(
    val id: String,
    val source: AlertSource,
    val raisedAt: Instant,
    val language: String,
    val place: AlertPlace? = null,
    val toldByPhone: List<String> = emptyList(),
    val reported: List<String>? = null,
    val messages: List<ToldContact> = emptyList(),
    val refusals: List<Problem> = emptyList(),
) {
    val isReceived: Boolean get() = reported != null
    val isRefused: Boolean get() = refusals.isNotEmpty()
    val mustSend: Boolean get() = !isRefused && reported != toldByPhone
    val mustAsk: Boolean get() = isReceived && messages.any { it.state == MessageState.Waiting }
}

class AlertBox(
    safeStorage: Storage,
    private val session: Session,
    private val settings: StateFlow<SettingValues>,
    private val later: LaterSending,
    private val retrySeconds: Int,
    private val now: () -> Instant = Clock.System::now,
) {
    private val saved = Saved(safeStorage, "emergency-alert", RaisedAlert.serializer())
    private val open = MutableStateFlow(saved.read())

    val current: StateFlow<RaisedAlert?> = open.asStateFlow()

    fun raise(
        source: AlertSource,
        place: AlertPlace?,
        language: String,
    ) {
        if (open.value != null) return
        keep { RaisedAlert(Uuid.random().toString(), source, now(), language, place) }
    }

    fun close() = keep { null }

    suspend fun keepSent() =
        combine(open, session.state) { alert, session ->
            alert?.takeIf { session.isSignedIn && (it.mustSend || it.mustAsk) }?.id
        }.distinctUntilChanged().collectLatest { id ->
            if (id == null) later.rest() else follow(id)
        }

    private suspend fun follow(id: String) {
        later.ask(onFreeNetworkOnly = false)

        while (true) {
            val alert = open.value?.takeIf { it.id == id } ?: return

            when {
                alert.isTooOld() -> close()
                alert.mustSend -> trySend(alert)
                alert.mustAsk -> tryAsk(alert)
                else -> return
            }

            delay(retrySeconds.seconds)
        }
    }

    private fun RaisedAlert.isTooOld() =
        !isReceived && now() - raisedAt > settings.value.wholeNumber("emergency.alert_hours").hours

    private suspend fun trySend(alert: RaisedAlert) =
        attempt(alert) {
            val answer: ReceivedAlert =
                session
                    .send(ALERTS, SUPPORT) {
                        json(
                            NewAlert(
                                alert.id,
                                alert.source,
                                alert.raisedAt,
                                alert.place,
                                alert.language,
                                alert.toldByPhone,
                            ),
                        )
                    }.read()
            change(alert.id) { it.copy(reported = alert.toldByPhone, messages = answer.messages) }
        }

    private suspend fun tryAsk(alert: RaisedAlert) =
        attempt(alert) {
            val answer: ReceivedAlert = session.send("$ALERTS/${alert.id}", SUPPORT).read()
            change(alert.id) { it.copy(messages = answer.messages) }
        }

    private suspend fun attempt(
        alert: RaisedAlert,
        work: suspend () -> Unit,
    ) {
        try {
            work()
        } catch (refusal: ServerRefusal) {
            if (refusal.status in FINAL || refusal.has(TOO_MANY)) {
                change(alert.id) { it.copy(refusals = refusal.problems) }
            }
        }
    }

    private fun change(
        id: String,
        next: (RaisedAlert) -> RaisedAlert,
    ) = keep { alert -> if (alert?.id == id) next(alert) else alert }

    private fun keep(next: (RaisedAlert?) -> RaisedAlert?) {
        open.update(next)

        try {
            saved.write(open.value)
        } catch (_: IOException) {
        }
    }

    private companion object {
        const val TOO_MANY = "alerts.too_many"
    }
}
