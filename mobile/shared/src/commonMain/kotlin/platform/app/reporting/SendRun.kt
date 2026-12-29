package platform.app.reporting

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import platform.app.Parts

class SendRun(
    private val scope: CoroutineScope,
    private val open: suspend () -> Parts,
) {
    private var job: Job? = null

    fun start(onEnd: (isAllSent: Boolean) -> Unit) {
        job?.cancel()
        job =
            scope.launch {
                val parts = open()
                val work = launch { parts.work.run() }
                val state = parts.reports.state.first { it.isResting }
                work.cancel()
                onEnd(parts.reports.isDone || state.needsPerson)
            }
    }

    fun stop() {
        job?.cancel()
    }
}
