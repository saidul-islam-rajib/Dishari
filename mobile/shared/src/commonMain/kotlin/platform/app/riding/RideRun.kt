package platform.app.riding

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.launch
import platform.app.Parts

class RideRun(
    private val scope: CoroutineScope,
    private val open: suspend () -> Parts,
) {
    private var job: Job? = null
    private var parts: Parts? = null

    val isRunning: Boolean get() = job?.isActive == true

    fun start() {
        if (isRunning) {
            parts?.watch?.waitLonger()
            return
        }

        job =
            scope.launch {
                val ready = open()
                parts = ready
                val work = launch { ready.work.run() }
                ready.watch.run()
                work.cancel()
            }
    }

    fun stop() {
        job?.cancel()
    }
}
