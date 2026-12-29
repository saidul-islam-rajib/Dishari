package platform.app.reporting

import io.ktor.client.plugins.timeout
import io.ktor.client.request.header
import io.ktor.client.request.setBody
import io.ktor.http.HttpMethod
import kotlinx.serialization.Serializable
import platform.app.account.OwnAge
import platform.app.account.Session
import platform.app.connection.Problem
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.connection.read
import platform.app.files.fingerprintOf
import platform.app.files.fingerprintOfParts
import kotlin.time.Duration
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

private val CONTENT_TYPES =
    ShotKind.entries.associate { it.ending to it.contentType } + ("mov" to "video/quicktime")

const val AGE_NEEDED = "uploads.age_needed"
const val NUMBER_NEEDED = "uploads.number_needed"
const val GUARDIAN_NEEDED = "uploads.guardian_needed"
const val BLOCKED = "misuse.blocked"
const val SUSPENDED = "misuse.suspended"
private const val PART_HEADER = "Part-Fingerprint"
private const val UPLOADS = "uploads"

@Serializable
data class WaitingFile(
    val name: String,
    val seenAt: Instant,
    val partBytes: Int,
    val owner: String? = null,
    val uploadId: String? = null,
) {
    val id: String get() = uploadId ?: readFileId(name)
}

fun Problem.readWait(): Duration? = readDetail("hours")?.toIntOrNull()?.hours

fun readFileId(name: String): String = name.substringBeforeLast('.')

@Serializable
private data class StartUpload(
    val id: String,
    val contentType: String,
    val bytes: Long,
    val partBytes: Int,
    val fingerprint: String,
)

@Serializable
private data class FinishUpload(
    val id: String,
)

@Serializable
private data class Upload(
    val state: String,
    val parts: Int,
    val kept: List<Int> = emptyList(),
    val refusal: String? = null,
)

sealed interface FileResult {
    data object Sent : FileResult

    data class Lost(
        val problem: Problem?,
    ) : FileResult

    data class NeedsPerson(
        val problem: Problem,
    ) : FileResult

    data class Later(
        val problem: Problem?,
        val after: Duration?,
    ) : FileResult
}

class FileSender(
    private val session: Session,
    private val shots: ShotFolder,
    private val age: OwnAge,
    private val uploadSeconds: Int,
) {
    suspend fun send(
        file: WaitingFile,
        folder: ShotFolder = shots,
    ): FileResult =
        try {
            val known = age.state.value?.takeIf { it.isReady } ?: age.read()

            when {
                !known.stated -> FileResult.NeedsPerson(Problem(AGE_NEEDED))
                known.needsGuardian -> FileResult.NeedsPerson(Problem(GUARDIAN_NEEDED))
                else -> upload(file, folder)
            }
        } catch (refusal: ServerRefusal) {
            explain(refusal)
        }

    private suspend fun upload(
        file: WaitingFile,
        folder: ShotFolder,
    ): FileResult {
        val bytes = folder.sizeOf(file.name)
        if (bytes == 0L) return FileResult.Lost(null)

        val prints =
            (
                0 until
                    countParts(
                        bytes,
                        file.partBytes,
                    )
            ).map { fingerprintOf(folder.read(file.name, it, file.partBytes)) }
        val plan =
            StartUpload(
                file.id,
                CONTENT_TYPES.getValue(file.name.substringAfterLast('.')),
                bytes,
                file.partBytes,
                fingerprintOfParts(prints),
            )
        val started = session.send(UPLOADS, EVIDENCE) { json(plan) }.read<Upload>()

        if (started.state in GONE) return FileResult.Lost(Problem(started.refusal ?: TOO_LATE))
        if (started.state != OPEN) return FileResult.Sent

        prints.indices.filter { it + 1 !in started.kept }.forEach { index ->
            val part = folder.read(file.name, index, file.partBytes)
            session.send("$UPLOADS/${file.id}/parts/${index + 1}", EVIDENCE) {
                method = HttpMethod.Put
                header(PART_HEADER, prints[index])
                timeout { requestTimeoutMillis = uploadSeconds.seconds.inWholeMilliseconds }
                setBody(part)
            }
        }
        session.send("$UPLOADS/finish", EVIDENCE) { json(FinishUpload(file.id)) }
        return FileResult.Sent
    }

    private suspend fun explain(refusal: ServerRefusal): FileResult {
        val problem = refusal.problems.first()

        return when {
            refusal.has(SENT_BEFORE) || refusal.has(CLOSED) -> {
                FileResult.Sent
            }

            refusal.has(AGE_NEEDED) || refusal.has(GUARDIAN_NEEDED) -> {
                readAgeAgain()
                FileResult.Later(null, null)
            }

            refusal.has(BLOCKED) -> {
                FileResult.Lost(problem)
            }

            refusal.has(TOO_MANY) || refusal.has(SUSPENDED) -> {
                FileResult.Later(problem, problem.readWait() ?: 1.hours)
            }

            refusal.has(PAUSED) || refusal.has(NUMBER_NEEDED) -> {
                FileResult.Later(problem, null)
            }

            refusal.has(PARTS_MISSING) || refusal.has(UNKNOWN) || refusal.status !in FINAL -> {
                FileResult.Later(null, null)
            }

            else -> {
                FileResult.Lost(problem)
            }
        }
    }

    private suspend fun readAgeAgain() {
        try {
            age.read()
        } catch (_: ServerRefusal) {
            return
        }
    }

    private fun countParts(
        bytes: Long,
        partBytes: Int,
    ): Int = ((bytes + partBytes - 1) / partBytes).toInt()

    private companion object {
        const val OPEN = "Open"
        val GONE = setOf("Leaving", "Deleted", "Locked")
        const val SENT_BEFORE = "uploads.sent_before"
        const val CLOSED = "uploads.closed"
        const val TOO_MANY = "uploads.too_many"
        const val PAUSED = "uploads.paused"
        const val PARTS_MISSING = "uploads.parts_missing"
        const val UNKNOWN = "uploads.unknown"
        const val TOO_LATE = "app.file_too_late"
    }
}
