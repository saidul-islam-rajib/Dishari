package platform.app.emergency

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.withTimeoutOrNull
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
import platform.app.shared.Sending
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant
import kotlin.uuid.Uuid

private const val ALERTS = "alerts"

enum class AlertSource { Button, Crash, Shake, Secret }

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
    val isTeamThere: Boolean = true,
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
    val isTeamThere: Boolean = true,
) {
    val isSecret: Boolean get() = source == AlertSource.Secret
    val isReceived: Boolean get() = reported != null
    val isRefused: Boolean get() = refusals.isNotEmpty()
    val mustSend: Boolean get() = !isRefused && reported != toldByPhone
    val isWaiting: Boolean get() = !isReceived && !isRefused
    val mustAsk: Boolean get() = isReceived && messages.any { it.state == MessageState.Waiting }

    fun untold(contacts: List<EmergencyContact>): List<EmergencyContact> {
        val failed = messages.filter { it.state == MessageState.Failed }.map { it.contactId }.toSet()
        return contacts.filter {
            it.state == ContactState.Agreed && it.id !in toldByPhone && (!isReceived || it.id in failed)
        }
    }
}

private fun RaisedAlert?.unlessSecret() = this?.takeUnless { it.isSecret }

class AlertBox(
    safeStorage: Storage,
    private val session: Session,
    private val contacts: StateFlow<List<EmergencyContact>>,
    private val sms: PhoneSms,
    private val write: suspend (RaisedAlert) -> String,
    private val settings: StateFlow<SettingValues>,
    private val later: LaterSending,
    private val retrySeconds: Int,
    private val now: () -> Instant = Clock.System::now,
) {
    private val saved = Saved(safeStorage, "emergency-alert", RaisedAlert.serializer())
    private val open = MutableStateFlow(saved.read())
    private val shown = MutableStateFlow(open.value.unlessSecret())
    private val hasTried = MutableStateFlow(false)

    val right: StateFlow<SmsRight> = sms.right

    val current: StateFlow<RaisedAlert?> = shown.asStateFlow()

    val sending: Flow<Sending> =
        combine(open, session.state, hasTried) { alert, session, hasTried ->
            val isDone = !session.isSignedIn || alert?.mustSend != true
            Sending(isDone, isDone || hasTried)
        }

    fun raise(
        source: AlertSource,
        place: AlertPlace?,
        language: String,
    ) {
        val before = open.value
        val belongs =
            when {
                before == null -> false
                before.isSecret -> source == AlertSource.Secret && before.isFresh()
                source == AlertSource.Button || source == AlertSource.Secret -> true
                else -> before.isFresh()
            }
        if (belongs) return
        keep { RaisedAlert(Uuid.random().toString(), source, now(), language, place) }
    }

    fun close() = keep { null }

    suspend fun keepSent() =
        try {
            keepSending()
        } finally {
            hasTried.value = false
        }

    private suspend fun keepSending() =
        combine(open, session.state, contacts, sms.right) { alert, session, contacts, right ->
            alert
                ?.takeIf {
                    session.isSignedIn && (it.mustSend || it.mustAsk || it.isForPhone(contacts, right))
                }?.id
        }.distinctUntilChanged().collectLatest { id ->
            if (id == null) later.rest() else follow(id)
        }

    private suspend fun follow(id: String) {
        hasTried.value = false
        later.ask(onFreeNetworkOnly = false)

        while (true) {
            val alert = open.value?.takeIf { it.id == id } ?: return

            when {
                alert.isTooOld() -> close()
                alert.mustSend -> trySend(alert)
                alert.mustAsk -> tryAsk(alert)
            }

            open.value?.takeIf { it.id == id }?.let { tellByPhone(it) }

            hasTried.value = true
            delay(retrySeconds.seconds)
        }
    }

    private fun RaisedAlert.isFresh() =
        now() - raisedAt < settings.value.wholeNumber("crash.same_alert_minutes").minutes

    private fun RaisedAlert.isSettledSecret() = isSecret && !mustSend && !mustAsk

    private fun RaisedAlert.isTooOld() =
        !isReceived && now() - raisedAt > settings.value.wholeNumber("emergency.alert_hours").hours

    suspend fun openReady(): ReadyMessage {
        val alert = shown.value ?: return ReadyMessage.NotSent
        val untold = alert.untold(contacts.value)
        if (untold.isEmpty()) return ReadyMessage.NotSent
        val result = sms.open(untold.map { it.number }, write(alert))
        if (result == ReadyMessage.Sent) markTold(untold.map { it.id })
        return result
    }

    fun markTold(contactIds: List<String>) {
        val id = open.value?.id ?: return
        change(id) { it.copy(toldByPhone = (it.toldByPhone + contactIds).distinct()) }
    }

    private fun RaisedAlert.isForPhone(
        contacts: List<EmergencyContact>,
        right: SmsRight,
    ) = !isSecret && right == SmsRight.Given && untold(contacts).isNotEmpty()

    private suspend fun tellByPhone(alert: RaisedAlert) {
        if (!alert.isForPhone(contacts.value, sms.right.value)) return
        if (alert.isWaiting && now() - alert.raisedAt < serverTime()) return
        val text = write(alert)

        alert.untold(contacts.value).forEach { contact ->
            if (open.value?.id == alert.id && sms.send(contact.number, text)) markTold(listOf(contact.id))
        }
    }

    private fun serverTime() = settings.value.wholeNumber("emergency.server_seconds").seconds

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
            change(alert.id) { it.received(answer).copy(reported = alert.toldByPhone) }
        }

    private suspend fun tryAsk(alert: RaisedAlert) =
        attempt(alert) {
            val answer: ReceivedAlert = session.send("$ALERTS/${alert.id}", SUPPORT).read()
            change(alert.id) { it.received(answer) }
        }

    private fun RaisedAlert.received(answer: ReceivedAlert) =
        copy(messages = answer.messages, isTeamThere = answer.isTeamThere)

    private suspend fun attempt(
        alert: RaisedAlert,
        work: suspend () -> Unit,
    ) {
        try {
            withTimeoutOrNull(serverTime()) { work() }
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
        open.update { alert -> next(alert)?.takeUnless { it.isSettledSecret() } }
        shown.value = open.value.unlessSecret()

        try {
            saved.write(open.value)
        } catch (_: IOException) {
        }
    }

    private companion object {
        const val TOO_MANY = "alerts.too_many"
    }
}
