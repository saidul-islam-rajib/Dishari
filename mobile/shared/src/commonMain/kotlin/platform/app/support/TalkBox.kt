package platform.app.support

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.update
import kotlinx.io.IOException
import kotlinx.serialization.builtins.ListSerializer
import platform.app.account.AccountCopy
import platform.app.account.Session
import platform.app.account.SessionState
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.connection.read
import platform.app.emergency.SUPPORT
import platform.app.reporting.FINAL
import platform.app.reporting.LaterSending
import platform.app.shared.Sending
import platform.app.shared.Waits
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant
import kotlin.uuid.Uuid

private const val TALKS = "tickets"

class TalkBox(
    safeStorage: Storage,
    private val session: Session,
    private val later: LaterSending,
    private val retrySeconds: Int,
    private val now: () -> Instant = Clock.System::now,
) {
    private val saved = Saved(safeStorage, "support-outbox", ListSerializer(WaitingWords.serializer()))
    private val outbox = MutableStateFlow(saved.read().orEmpty())
    private val hasFailed = MutableStateFlow(false)
    private val copy =
        AccountCopy(
            Saved(safeStorage, "support-talks", ListSerializer(Talk.serializer())),
            emptyList(),
            session,
            retrySeconds,
        ) { session.send(TALKS, SUPPORT).read() }

    val talks: StateFlow<List<Talk>> = copy.now

    val waiting: StateFlow<List<WaitingWords>> = outbox.asStateFlow()

    val sending: Flow<Sending> =
        combine(outbox, session.state, hasFailed) { words, session, hasFailed ->
            val isDone = words.next(session) == null
            Sending(isDone, isDone || hasFailed)
        }

    suspend fun keepFresh() = copy.keepFresh()

    suspend fun look() {
        copy.tryRefresh()
    }

    fun ask(
        kind: TalkKind,
        text: String,
        wantsCall: Boolean,
    ): String {
        val id = Uuid.random().toString()
        add(WaitingWords(id, id, text.trim(), now(), TalkStart(kind, wantsCall), readOwner()))
        return id
    }

    fun findOpen(kind: TalkKind): String? =
        waiting.value.find { it.start?.kind == kind }?.talkId
            ?: talks.value
                .find { it.ticket.kind == kind && it.ticket.state != TalkState.Closed }
                ?.ticket
                ?.id

    fun write(
        talkId: String,
        text: String,
    ) = add(WaitingWords(Uuid.random().toString(), talkId, text.trim(), now(), owner = readOwner()))

    fun discard(words: WaitingWords) = keep { all -> all.filterNot { it.id == words.id || it.talkId == words.id } }

    fun retry(words: WaitingWords) =
        keep { all -> all.map { if (it.id == words.id) it.copy(problems = emptyList()) else it } }

    suspend fun close(talk: Talk) =
        keepAnswer(session.send("$TALKS/close", SUPPORT) { json(OneTalk(talk.ticket.id)) }.read())

    suspend fun keepSent() =
        try {
            keepSending()
        } finally {
            hasFailed.value = false
        }

    private suspend fun keepSending() =
        combine(outbox, session.state) { words, session -> words.next(session) }
            .distinctUntilChanged()
            .collectLatest { words -> if (words == null) later.rest() else send(words) }

    private suspend fun send(words: WaitingWords) {
        val waits = Waits(retrySeconds.seconds)
        hasFailed.value = false
        later.ask(onFreeNetworkOnly = false)

        while (true) {
            try {
                if (session.state.value.account == null) session.readAccount()
                if (words.isOfOther(session.state.value)) return discard(words)
                keepAnswer(post(words))
                return keep { all -> all.filterNot { it.id == words.id } }
            } catch (refusal: ServerRefusal) {
                if (refusal.status in FINAL || refusal.status == LIMITED) {
                    return keep { all ->
                        all.map { if (it.id == words.id) it.copy(problems = refusal.problems) else it }
                    }
                }
                hasFailed.value = true
                delay(waits.next())
            }
        }
    }

    private suspend fun post(words: WaitingWords): Talk =
        if (words.start == null) {
            session.send("$TALKS/write", SUPPORT) { json(MoreWords(words.talkId, words.id, words.text)) }.read()
        } else {
            session
                .send(TALKS, SUPPORT) {
                    json(NewTalk(words.id, words.start.kind, words.text, words.start.wantsCall))
                }.read()
        }

    private fun keepAnswer(talk: Talk) =
        copy.keep(
            (talks.value.filterNot { it.ticket.id == talk.ticket.id } + talk)
                .sortedWith(
                    compareBy<Talk> { it.ticket.state == TalkState.Closed }.thenByDescending { it.ticket.changedAt },
                ),
        )

    private fun List<WaitingWords>.next(session: SessionState): WaitingWords? {
        val stuck = filter { it.problems.isNotEmpty() }.map { it.talkId }.toSet()
        return firstOrNull { session.isSignedIn && it.talkId !in stuck }
    }

    private fun WaitingWords.isOfOther(session: SessionState) = owner != null && owner != session.account?.id

    private fun readOwner(): String? =
        session.state.value.account
            ?.id

    private fun add(words: WaitingWords) = keep { it + words }

    private fun keep(next: (List<WaitingWords>) -> List<WaitingWords>) {
        outbox.update(next)

        try {
            saved.write(outbox.value)
        } catch (_: IOException) {
        }
    }

    private companion object {
        const val LIMITED = 429
    }
}
