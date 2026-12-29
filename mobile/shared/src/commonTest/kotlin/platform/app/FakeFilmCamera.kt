package platform.app

import kotlinx.coroutines.CompletableDeferred
import kotlinx.io.buffered
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.writeString
import platform.app.collecting.FilmCamera
import platform.app.collecting.FilmEnd
import platform.app.collecting.FilmPlan

class FakeFilmCamera : FilmCamera {
    override val isPossible = true
    val plans = mutableListOf<FilmPlan>()
    val finished = mutableListOf<String>()
    var isAllowed = true
    var isFree = true
    var closed = 0
    private var waiting = CompletableDeferred<FilmEnd>()

    fun end(how: FilmEnd) = waiting.complete(how)

    override suspend fun askRight() = isAllowed

    override suspend fun film(
        path: Path,
        plan: FilmPlan,
        onStart: () -> Unit,
    ): FilmEnd {
        plans += plan
        if (!isFree) return FilmEnd.Interrupted
        waiting = CompletableDeferred()
        SystemFileSystem.sink(path).buffered().use { it.writeString("video") }
        onStart()

        try {
            return waiting.await()
        } finally {
            finished += path.name
        }
    }

    override suspend fun close() {
        closed++
    }
}
