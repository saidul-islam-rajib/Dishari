package platform.app

import kotlinx.io.buffered
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.writeString
import platform.app.reporting.Camera
import platform.app.reporting.ShotKind
import platform.app.reporting.ShotResult
import kotlin.time.Duration

class FakeCamera(
    vararg results: ShotResult,
    override val kinds: Set<ShotKind> = ShotKind.entries.toSet(),
    private val content: String = "picture",
) : Camera {
    private val next = ArrayDeque(results.toList())
    val asked = mutableListOf<Pair<ShotKind, Duration>>()
    val shrunk = mutableListOf<Int>()

    override suspend fun shrink(
        path: Path,
        longestPixels: Int,
    ) {
        shrunk += longestPixels
    }

    override suspend fun take(
        kind: ShotKind,
        path: Path,
        longest: Duration,
    ): ShotResult {
        asked += kind to longest
        val result = next.removeFirstOrNull() ?: ShotResult.Taken

        if (result == ShotResult.Taken) {
            SystemFileSystem.sink(path).buffered().use { it.writeString(content) }
        }

        return result
    }
}
