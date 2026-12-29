package platform.app.reporting

import kotlinx.io.files.FileSystem
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlin.time.Duration
import kotlin.uuid.Uuid

enum class ShotKind(
    val ending: String,
) {
    Picture("jpg"),
    Video("mp4"),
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

    fun has(name: String): Boolean = (files.metadataOrNull(find(name))?.size ?: 0) > 0

    fun delete(name: String) = files.delete(find(name), mustExist = false)
}
