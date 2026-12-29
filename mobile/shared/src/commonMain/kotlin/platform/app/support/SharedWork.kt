package platform.app.support

import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

class SharedWork(
    private val work: suspend () -> Unit,
) {
    private val turn = Mutex()

    suspend fun run() = turn.withLock { work() }
}
