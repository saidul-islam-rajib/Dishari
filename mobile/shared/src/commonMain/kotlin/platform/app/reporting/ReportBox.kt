package platform.app.reporting

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.first
import kotlinx.io.IOException
import kotlinx.serialization.Serializable
import platform.app.account.OwnAge
import platform.app.account.Session
import platform.app.connection.Network
import platform.app.connection.NetworkWatch
import platform.app.connection.Problem
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.settings.Preferences
import platform.app.shared.Waits
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

const val EVIDENCE = "evidence"

private const val FORBIDDEN = 403

internal val FINAL = setOf(400, 404, 409, 422)

@Serializable
data class WaitingDangerReports(
    val all: List<DangerReport> = emptyList(),
    val files: List<WaitingFile> = emptyList(),
)

data class SendState(
    val isResting: Boolean = false,
    val needsPerson: Boolean = false,
    val hold: Problem? = null,
)

class SendRules(
    val retrySeconds: Int,
    val oldestDays: Int,
    val findPartBytes: () -> Int,
)

private sealed interface Step {
    data object Nothing : Step

    data object Waiting : Step

    data class Report(
        val report: DangerReport,
    ) : Step

    data class File(
        val file: WaitingFile,
    ) : Step
}

class ReportBox(
    storage: Storage,
    private val session: Session,
    private val sender: FileSender,
    private val age: OwnAge,
    private val shots: ShotFolder,
    private val network: NetworkWatch,
    private val preferences: StateFlow<Preferences>,
    private val later: LaterSending,
    private val rules: SendRules,
    private val now: () -> Instant = Clock.System::now,
) {
    private val saved = Saved(storage, "danger-reports", WaitingDangerReports.serializer())
    private val kept = MutableStateFlow(saved.read() ?: WaitingDangerReports())
    private val refused = MutableStateFlow<List<Problem>>(emptyList())
    private val written = MutableStateFlow(true)
    private val current = MutableStateFlow(SendState())

    val waiting: StateFlow<WaitingDangerReports> = kept.asStateFlow()

    val isDone: Boolean get() =
        kept.value.run { all.isEmpty() && files.isEmpty() }

    val problems: StateFlow<List<Problem>> = refused.asStateFlow()

    val isSaved: StateFlow<Boolean> = written.asStateFlow()

    val state: StateFlow<SendState> = current.asStateFlow()

    fun add(report: DangerReport) {
        refused.value = emptyList()
        keep(kept.value.copy(all = kept.value.all + report))
        cleanFiles()
    }

    fun cleanFiles() {
        val needed = kept.value.all.flatMap { it.files } + kept.value.files.map { it.name }
        shots.keepOnly(needed.toSet())
    }

    suspend fun keepSent() =
        try {
            keepSending()
        } finally {
            current.value = SendState()
        }

    private suspend fun keepSending() =
        combine(kept, session.state, network.state, preferences) { box, session, network, preferences ->
            val canSendFiles = network == Network.Free || preferences.filesOnMobile
            val hasWork = session.isSignedIn && (box.all.isNotEmpty() || box.files.isNotEmpty())

            when {
                !hasWork -> later.rest()
                else -> later.ask(onFreeNetworkOnly = box.all.isEmpty() && !preferences.filesOnMobile)
            }
            when {
                !hasWork -> Step.Nothing
                network == Network.None -> Step.Waiting
                box.all.isNotEmpty() -> Step.Report(box.all.first())
                canSendFiles -> Step.File(box.files.first())
                else -> Step.Waiting
            }
        }.distinctUntilChanged().collectLatest { step ->
            current.value = SendState(isResting = step is Step.Nothing || step is Step.Waiting)

            when (step) {
                is Step.Report -> {
                    sendReport(step.report)
                }

                is Step.File -> {
                    sendFile(step.file)
                }

                Step.Nothing, Step.Waiting -> {}
            }
        }

    private suspend fun sendReport(report: DangerReport) {
        val waits = Waits(rules.retrySeconds.seconds)

        while (true) {
            try {
                val owner = readOwner()
                sendWords(report.copy(files = report.files.map(::readFileId)))
                val files = report.files.map { WaitingFile(it, report.seenAt, rules.findPartBytes(), owner) }
                keep(WaitingDangerReports(kept.value.all.without(report), kept.value.files + files))
                return
            } catch (refusal: ServerRefusal) {
                if (refusal.status in FINAL || refusal.has(BLOCKED) || report.isForbidden(refusal)) {
                    refused.value = refusal.problems
                    report.files.forEach(shots::delete)
                    keep(kept.value.copy(all = kept.value.all.without(report)))
                    return
                }
                val problem = refusal.problems.first().takeIf { it.code == SUSPENDED }
                rest(SendState(isResting = true, hold = problem), problem?.readWait() ?: waits.next())
            }
        }
    }

    private suspend fun sendWords(report: DangerReport) {
        val visit = report.visit

        if (visit == null) {
            session.send("reports", EVIDENCE) { json(report) }
        } else {
            session.send("visits", EVIDENCE) { json(report.toSentVisit(visit)) }
        }
    }

    private fun DangerReport.isForbidden(refusal: ServerRefusal) = visit != null && refusal.status == FORBIDDEN

    private suspend fun sendFile(file: WaitingFile) {
        val waits = Waits(rules.retrySeconds.seconds)

        while (true) {
            val result = if (isUseless(file)) FileResult.Lost(null) else sender.send(file)

            when (result) {
                FileResult.Sent -> {
                    return finish(file)
                }

                is FileResult.Lost -> {
                    result.problem?.let { refused.value = listOf(it) }
                    return finish(file)
                }

                is FileResult.NeedsPerson -> {
                    current.value = SendState(isResting = true, needsPerson = true, hold = result.problem)
                    age.state.first { it?.isReady == true }
                    current.value = SendState()
                }

                is FileResult.Later -> {
                    rest(SendState(isResting = true, hold = result.problem), result.after ?: waits.next())
                }
            }
        }
    }

    private suspend fun rest(
        state: SendState,
        time: Duration,
    ) {
        current.value = state
        delay(time)
        current.value = SendState()
    }

    private suspend fun readOwner(): String? {
        if (session.state.value.account == null) session.readAccount()
        return session.state.value.account
            ?.id
    }

    private fun isUseless(file: WaitingFile): Boolean {
        val person =
            session.state.value.account
                ?.id
        val isOfOther = file.owner != null && person != null && file.owner != person
        return isOfOther || file.seenAt < now() - rules.oldestDays.days
    }

    private fun finish(file: WaitingFile) {
        shots.delete(file.name)
        keep(kept.value.copy(files = kept.value.files.filterNot { it.name == file.name }))
    }

    private fun List<DangerReport>.without(report: DangerReport) = filterNot { it.id == report.id }

    private fun keep(next: WaitingDangerReports) {
        written.value =
            try {
                saved.write(next)
                true
            } catch (_: IOException) {
                false
            }
        kept.value = next
    }
}
