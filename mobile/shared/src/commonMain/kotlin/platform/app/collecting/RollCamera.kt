package platform.app.collecting

import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import kotlinx.io.files.Path
import kotlin.time.Duration.Companion.seconds

interface FilmRoll {
    fun start(
        path: Path,
        plan: FilmPlan,
        onStart: () -> Unit,
        onEnd: (FilmEnd) -> Unit,
    )

    fun stop()

    fun close()
}

class RollCamera(
    private val openRoll: suspend (FilmPlan) -> FilmRoll?,
) {
    private var roll: FilmRoll? = null

    suspend fun film(
        path: Path,
        plan: FilmPlan,
        onStart: () -> Unit,
    ): FilmEnd =
        withContext(Dispatchers.Main) {
            try {
                val open = roll ?: openRoll(plan).also { roll = it }
                if (open == null) FilmEnd.Interrupted else filmOn(open, path, plan, onStart)
            } catch (_: IllegalArgumentException) {
                giveUp()
            } catch (_: IllegalStateException) {
                giveUp()
            }
        }

    suspend fun close() =
        withContext(Dispatchers.Main) {
            roll?.close()
            roll = null
        }

    private suspend fun filmOn(
        roll: FilmRoll,
        path: Path,
        plan: FilmPlan,
        onStart: () -> Unit,
    ): FilmEnd {
        val started = CompletableDeferred<Unit>()
        val ended = CompletableDeferred<FilmEnd>()

        try {
            roll.start(
                path,
                plan,
                onStart = { if (started.complete(Unit)) onStart() },
                onEnd = {
                    ended.complete(it)
                    started.complete(Unit)
                },
            )
            val isRunning = withTimeoutOrNull(LONGEST_START) { started.await() } != null
            return if (isRunning) ended.await() else giveUp()
        } finally {
            roll.stop()
            withContext(NonCancellable) { withTimeoutOrNull(LONGEST_END) { ended.await() } }
        }
    }

    private suspend fun giveUp(): FilmEnd {
        close()
        return FilmEnd.Interrupted
    }

    private companion object {
        val LONGEST_START = 10.seconds
        val LONGEST_END = 10.seconds
    }
}
