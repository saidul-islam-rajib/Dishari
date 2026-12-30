package platform.app.joining

import io.ktor.client.plugins.timeout
import io.ktor.client.request.HttpRequestBuilder
import io.ktor.client.request.setBody
import io.ktor.client.statement.HttpResponse
import io.ktor.http.HttpMethod
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.getAndUpdate
import kotlinx.coroutines.flow.map
import kotlinx.serialization.builtins.ListSerializer
import platform.app.account.Session
import platform.app.connection.Problem
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.reporting.ShotFolder
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Duration.Companion.seconds
import kotlin.uuid.Uuid

private const val UNKNOWN_PICTURE = "papers.unknown_picture"
private const val NOT_THERE = 404

class PaperBox(
    safeStorage: Storage,
    private val session: Session,
    private val folder: ShotFolder,
    private val uploadSeconds: Int,
) {
    private val saved = Saved(safeStorage, "paper-drafts", ListSerializer(PaperDraft.serializer()))
    private val kept = MutableStateFlow(saved.read().orEmpty())

    val drafts: StateFlow<List<PaperDraft>> = kept.asStateFlow()

    suspend fun keepClean() =
        session.state
            .map { if (it.isSignedIn) it.account?.id ?: ANYONE else null }
            .distinctUntilChanged()
            .collect(::clean)

    fun change(
        draft: PaperDraft,
        change: (PaperDraft) -> PaperDraft,
    ) {
        val known = kept.value.find { it.isFor(draft.kind, draft.vehicleId) } ?: draft.copy(owner = findAccount())
        val fresh = if (known.wasTried) known.copy(id = Uuid.random().toString(), wasTried = false) else known
        replace(draft, change(fresh))
    }

    fun read(picture: TakenPicture): ByteArray = folder.read(picture.name, 0, folder.sizeOf(picture.name).toInt())

    fun forget(draft: PaperDraft) = replace(draft, null)

    suspend fun send(
        kind: PaperKind,
        vehicleId: String?,
        path: String,
        fill: HttpRequestBuilder.(PaperDraft) -> Unit = { json(it.toPaper(kind)) },
    ): HttpResponse {
        val find = { kept.value.first { it.isFor(kind.key, vehicleId) } }
        if (kind.hasLastDay) find().lastDay.read()

        kind.pictures.forEach { side ->
            val picture = find().pictures.getValue(side)

            if (!picture.isSent) {
                sendPicture(picture, find(), side)
                replace(find(), find().withPicture(side, picture.copy(isSent = true)))
            }
        }

        val draft = find().copy(wasTried = true)
        replace(draft, draft)

        return try {
            session.send(path, IDENTITY) { fill(draft) }
        } catch (refusal: ServerRefusal) {
            if (refusal.has(UNKNOWN_PICTURE)) {
                replace(draft, draft.copy(pictures = draft.pictures.mapValues { (_, one) -> one.copy(isSent = false) }))
            }
            throw refusal
        }
    }

    private suspend fun sendPicture(
        picture: TakenPicture,
        draft: PaperDraft,
        side: String,
    ) {
        if (!folder.has(picture.name)) {
            replace(draft, draft.copy(pictures = draft.pictures - side))
            throw ServerRefusal(NOT_THERE, listOf(Problem(UNKNOWN_PICTURE)))
        }

        session.send("pictures/${picture.id}", IDENTITY) {
            method = HttpMethod.Put
            timeout { requestTimeoutMillis = uploadSeconds.seconds.inWholeMilliseconds }
            setBody(read(picture))
        }
    }

    private fun clean(account: String?) =
        keep { all ->
            all.filter { account != null && (account == ANYONE || it.owner == null || it.owner == account) }
        }

    private fun replace(
        old: PaperDraft,
        new: PaperDraft?,
    ) = keep { all -> all.filterNot { it.isFor(old.kind, old.vehicleId) } + listOfNotNull(new) }

    private fun keep(change: (List<PaperDraft>) -> List<PaperDraft>) {
        val before = kept.getAndUpdate(change)
        if (kept.value != before) saved.write(kept.value)
        folder.keepOnly(
            kept.value
                .flatMap { it.pictures.values }
                .map { it.name }
                .toSet(),
        )
    }

    private fun findAccount() =
        session.state.value.account
            ?.id

    private companion object {
        const val ANYONE = ""
    }
}

internal fun PaperDraft.withPicture(
    side: String,
    picture: TakenPicture,
) = copy(pictures = pictures + (side to picture))

private fun PaperDraft.toPaper(kind: PaperKind) =
    GivenPaper(
        id = id,
        kind = this.kind,
        vehicleId = vehicleId,
        name = name.ifBlank { null },
        number = number.takeIf { kind.number != null },
        lastDay = if (kind.hasLastDay) lastDay.read() else null,
        pictures = kind.pictures.map { SidePicture(it, pictures.getValue(it).id) },
    )
