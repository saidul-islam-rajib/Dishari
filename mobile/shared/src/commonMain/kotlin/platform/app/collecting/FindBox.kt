package platform.app.collecting

import io.ktor.client.statement.bodyAsBytes
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.serialization.Serializable
import kotlinx.serialization.builtins.ListSerializer
import platform.app.account.AccountCopy
import platform.app.account.Session
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.connection.read
import platform.app.reporting.EVIDENCE
import platform.app.reporting.UPLOADS
import platform.app.storage.Saved
import platform.app.storage.Storage

private const val FINDS = "finds"
private const val CHECKED = "Checked"

@Serializable
data class FindFile(
    val id: String,
    val state: String? = null,
    val hidden: Boolean = false,
)

@Serializable
data class OwnFind(
    val id: String,
    val type: String,
    val files: List<FindFile> = emptyList(),
) {
    val picture: String? get() = files.firstOrNull { it.state == CHECKED && !it.hidden }?.id
}

enum class FindAnswer { Yes, No, NotSure }

@Serializable
private data class SentAnswer(
    val id: String,
    val answer: FindAnswer,
)

class FindBox(
    safeStorage: Storage,
    private val session: Session,
    private val rights: StateFlow<Set<String>>,
    retrySeconds: Int,
) {
    private val copy =
        AccountCopy(
            Saved(safeStorage, "own-finds", ListSerializer(OwnFind.serializer())),
            emptyList(),
            session,
            retrySeconds,
        ) { if (isAllowed(rights.value)) session.send(FINDS, EVIDENCE).read() else emptyList() }

    val open: Flow<List<OwnFind>> =
        copy.now.combine(rights) { finds, rights ->
            if (isAllowed(rights)) finds.filter { it.picture != null } else emptyList()
        }

    suspend fun keepFresh() = copy.keepFresh()

    suspend fun look() {
        copy.tryRefresh()
    }

    suspend fun readPicture(find: OwnFind): ByteArray? =
        try {
            find.picture?.let { session.send("$UPLOADS/$it/file", EVIDENCE).bodyAsBytes() }
        } catch (_: ServerRefusal) {
            null
        }

    suspend fun answer(
        find: OwnFind,
        answer: FindAnswer,
    ) {
        try {
            session.send("$FINDS/answer", EVIDENCE) { json(SentAnswer(find.id, answer)) }
        } catch (refusal: ServerRefusal) {
            if (refusal.status !in GONE) throw refusal
        }
        copy.keep(copy.now.value - find)
        if (copy.now.value.isEmpty()) look()
    }

    private fun isAllowed(rights: Set<String>) = RECORD_RIDES in rights

    private companion object {
        val GONE = setOf(404, 409)
    }
}
