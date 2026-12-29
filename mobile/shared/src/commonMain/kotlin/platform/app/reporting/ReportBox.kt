package platform.app.reporting

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.serialization.Serializable
import platform.app.account.Session
import platform.app.connection.Problem
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Duration.Companion.seconds

const val EVIDENCE = "evidence"

@Serializable
data class WaitingDangerReports(
    val all: List<DangerReport> = emptyList(),
)

class ReportBox(
    storage: Storage,
    private val session: Session,
    private val retrySeconds: () -> Int,
) {
    private val saved = Saved(storage, "danger-reports", WaitingDangerReports.serializer())
    private val kept = MutableStateFlow(saved.read()?.all.orEmpty())
    private val refused = MutableStateFlow<List<Problem>>(emptyList())

    val waiting: StateFlow<List<DangerReport>> = kept.asStateFlow()

    val problems: StateFlow<List<Problem>> = refused.asStateFlow()

    fun add(report: DangerReport) {
        refused.value = emptyList()
        keep(kept.value + report)
    }

    suspend fun keepSent() =
        combine(kept, session.state) { reports, state ->
            reports.firstOrNull { it.files.isEmpty() }.takeIf { state.isSignedIn }
        }.collectLatest { next ->
            if (next != null) {
                while (!trySend(next)) delay(retrySeconds().seconds)
                keep(kept.value.filterNot { it.id == next.id })
            }
        }

    private suspend fun trySend(report: DangerReport): Boolean =
        try {
            session.send("reports", EVIDENCE) { json(report) }
            true
        } catch (refusal: ServerRefusal) {
            val isFinal = refusal.status in FINAL
            if (isFinal) refused.value = refusal.problems
            isFinal
        }

    private fun keep(reports: List<DangerReport>) {
        saved.write(WaitingDangerReports(reports))
        kept.value = reports
    }

    private companion object {
        val FINAL = setOf(400, 404, 409, 422)
    }
}
