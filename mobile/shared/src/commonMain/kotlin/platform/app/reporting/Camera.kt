package platform.app.reporting

import kotlinx.io.buffered
import kotlinx.io.files.FileSystem
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.readByteArray
import kotlin.time.Duration
import kotlin.uuid.Uuid

enum class ShotKind(
    val ending: String,
    val contentType: String,
    val icon: String,
) {
    Picture("jpg", "image/jpeg", "camera"),
    Video("mp4", "video/mp4", "video"),
}

enum class ShotResult {
    Taken,
    Cancelled,
    NotAllowed,
    NotPossible,
}

interface Camera {
    val kinds: Set<ShotKind>

    suspend fun take(
        kind: ShotKind,
        path: Path,
        longest: Duration,
    ): ShotResult

    suspend fun shrink(
        path: Path,
        longestPixels: Int,
    ) = Unit
}

object NoCamera : Camera {
    override val kinds = emptySet<ShotKind>()

    override suspend fun take(
        kind: ShotKind,
        path: Path,
        longest: Duration,
    ) = ShotResult.NotPossible
}

class ShotFolder(
    private val folder: Path,
    private val files: FileSystem = SystemFileSystem,
) {
    fun reserve(kind: ShotKind): String {
        files.createDirectories(folder)
        return "${Uuid.random()}.${kind.ending}"
    }

    fun find(name: String) = Path(folder, name)

    fun has(name: String): Boolean = sizeOf(name) > 0

    fun sizeOf(name: String): Long = files.metadataOrNull(find(name))?.size ?: 0

    fun read(
        name: String,
        part: Int,
        partBytes: Int,
    ): ByteArray =
        files.source(find(name)).buffered().use {
            it.skip(part.toLong() * partBytes)
            it.readByteArray(minOf(partBytes.toLong(), sizeOf(name) - part.toLong() * partBytes).toInt())
        }

    fun write(
        name: String,
        content: ByteArray,
    ) {
        files.createDirectories(folder)
        files.sink(find(name)).buffered().use { it.write(content) }
    }

    fun keepOnly(names: Set<String>) {
        if (!files.exists(folder)) return
        files
            .list(folder)
            .map { it.name }
            .filterNot(names::contains)
            .forEach(::delete)
    }

    fun delete(name: String) = files.delete(find(name), mustExist = false)
}
