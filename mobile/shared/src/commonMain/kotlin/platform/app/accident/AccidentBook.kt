package platform.app.accident

import io.ktor.client.statement.HttpResponse
import io.ktor.client.statement.readRawBytes
import io.ktor.http.contentType
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.update
import kotlinx.io.IOException
import kotlinx.io.files.Path
import kotlinx.serialization.Serializable
import kotlinx.serialization.builtins.ListSerializer
import platform.app.account.Session
import platform.app.account.SessionState
import platform.app.connection.Problem
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.connection.read
import platform.app.reporting.EVIDENCE
import platform.app.reporting.FileResult
import platform.app.reporting.FileSender
import platform.app.reporting.ShotFolder
import platform.app.reporting.UPLOADS
import platform.app.reporting.WaitingFile
import platform.app.reporting.readFileId
import platform.app.shared.Waits
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

private const val LATER = "app.accident_later"
private const val NOT_USABLE = "app.accident_picture_not_usable"
private const val NOT_FOUND = 404

@Serializable
private data class SeenUpload(
    val state: String,
    val refusal: String? = null,
)

@Serializable
private data class OneUpload(
    val id: String,
)

class AccidentRules(
    val retrySeconds: Int,
    val findPartBytes: () -> Int,
    val findKeptDays: () -> Int,
)

class AccidentBook(
    safeStorage: Storage,
    private val session: Session,
    private val sender: FileSender,
    private val folder: ShotFolder,
    private val rules: AccidentRules,
    private val now: () -> Instant = Clock.System::now,
) {
    private val saved = Saved(safeStorage, "accident-reports", ListSerializer(AccidentReport.serializer()))
    private val kept = MutableStateFlow(saved.read().orEmpty())

    val reports: Flow<List<AccidentReport>> =
        combine(kept, session.state) { all, session -> all.filter { it.isFor(session) } }

    suspend fun keepClean() =
        session.state
            .map { it.account?.id }
            .distinctUntilChanged()
            .collect(::clean)

    private fun clean(account: String?) {
        val oldest = now() - rules.findKeptDays().days
        kept.value
            .filterNot { it.madeAt >= oldest && (account == null || it.owner == null || it.owner == account) }
            .forEach(::delete)
    }

    fun keep(report: AccidentReport) {
        val owner =
            session.state.value.account
                ?.id
        change { all -> listOf(report.copy(owner = owner)) + all.filterNot { it.id == report.id } }
        folder.keepOnly(kept.value.flatMap { it.files }.toSet())
    }

    fun delete(report: AccidentReport) {
        change { all -> all.filterNot { it.id == report.id } }
        report.files.forEach(folder::delete)
    }

    fun closeReminder(report: AccidentReport) =
        change { all -> all.map { if (it.id == report.id) it.copy(remindsOfAid = false) else it } }

    fun findPicture(name: String): Path = folder.find(name)

    fun readPicture(name: String): ByteArray = folder.read(name, 0, folder.sizeOf(name).toInt())

    suspend fun hideFaces(id: String) {
        while (true) {
            val report = kept.value.find { it.id == id } ?: return
            val picture = report.pictures.find { !it.isSettled } ?: return
            val settled =
                when (
                    val result =
                        sender.send(
                            WaitingFile(picture.name, report.madeAt, rules.findPartBytes()),
                            folder,
                        )
                ) {
                    is FileResult.Sent -> bringBack(picture)
                    is FileResult.Lost -> picture.copy(problem = result.problem ?: Problem(NOT_USABLE))
                    is FileResult.NeedsPerson -> throw ServerRefusal(0, listOf(result.problem))
                    is FileResult.Later -> throw ServerRefusal(0, listOf(result.problem ?: Problem(LATER)))
                }
            change { all ->
                all.map { one ->
                    if (one.id != id) return@map one
                    one.copy(pictures = one.pictures.map { if (it.name == picture.name) settled else it })
                }
            }
            settled.hidden?.let { forget(readFileId(picture.name)) }
        }
    }

    private suspend fun bringBack(picture: AccidentPicture): AccidentPicture {
        val uploadId = readFileId(picture.name)
        val waits = Waits(rules.retrySeconds.seconds)

        while (true) {
            val upload =
                try {
                    session.send("$UPLOADS/$uploadId", EVIDENCE).read<SeenUpload>()
                } catch (refusal: ServerRefusal) {
                    if (refusal.status == NOT_FOUND) return picture.copy(problem = Problem(NOT_USABLE))
                    throw refusal
                }

            when (upload.state) {
                CHECKED -> return save(picture, uploadId, session.send("$UPLOADS/$uploadId/file", EVIDENCE))
                in WAITING -> delay(waits.next())
                else -> return picture.copy(problem = Problem(upload.refusal ?: NOT_USABLE))
            }
        }
    }

    private suspend fun save(
        picture: AccidentPicture,
        uploadId: String,
        file: HttpResponse,
    ): AccidentPicture {
        val ending = file.contentType()?.contentSubtype ?: picture.name.substringAfterLast('.')
        val name = "$uploadId-hidden.$ending"

        try {
            folder.write(name, file.readRawBytes())
        } catch (_: IOException) {
            throw ServerRefusal(0, listOf(Problem(FULL)))
        }
        return picture.copy(hidden = name)
    }

    private suspend fun forget(uploadId: String) {
        try {
            session.send("$UPLOADS/delete", EVIDENCE) { json(OneUpload(uploadId)) }
        } catch (_: ServerRefusal) {
            return
        }
    }

    private fun AccidentReport.isFor(session: SessionState) = owner == null || owner == session.account?.id

    private fun change(next: (List<AccidentReport>) -> List<AccidentReport>) {
        val before = kept.value
        kept.update(next)
        if (kept.value == before) return

        try {
            saved.write(kept.value)
        } catch (_: IOException) {
        }
    }

    private companion object {
        const val CHECKED = "Checked"
        const val FULL = "app.accident_phone_full"
        val WAITING = setOf("Open", "Received")
    }
}
