package platform.app.reporting

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.combine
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
                val states =
                    combine(parts.reports.state, parts.rideBox.state) { reports, rides -> listOf(reports, rides) }
                val ended = states.first { all -> all.all { it.isResting } }
                work.cancel()
                onEnd((parts.reports.isDone && parts.rideBox.isDone) || ended.any { it.needsPerson })
            }
    }

    fun stop() {
        job?.cancel()
    }
}
