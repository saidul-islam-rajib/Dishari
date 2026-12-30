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
                val files =
                    combine(parts.reports.state, parts.rideBox.state) { reports, rides -> listOf(reports, rides) }
                val words = combine(parts.alerts.sending, parts.talks.sending) { alert, talks -> listOf(alert, talks) }
                val (fileStates, wordStates) =
                    combine(files, words) { files, words -> files to words }.first { (files, words) ->
                        files.all { it.isResting } && words.all { it.isResting }
                    }
                work.cancel()
                val isSent = parts.reports.isDone && parts.rideBox.isDone
                onEnd((isSent || fileStates.any { it.needsPerson }) && wordStates.all { it.isDone })
            }
    }

    fun stop() {
        job?.cancel()
    }
}
