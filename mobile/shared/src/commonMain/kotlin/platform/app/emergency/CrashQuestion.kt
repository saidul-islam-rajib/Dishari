package platform.app.emergency

import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.launch
import kotlinx.io.IOException
import kotlinx.serialization.serializer
import platform.app.riding.Elapsed
import platform.app.settings.SettingValues
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.math.ceil
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

sealed interface CrashStep {
    data class Asking(
        val secondsLeft: Int,
    ) : CrashStep

    data object Unanswered : CrashStep
}

data class QuestionRules(
    val savedAs: String,
    val answerSeconds: String,
)

val CRASH_RULES = QuestionRules("crash-question", "crash.answer_seconds")

val SHAKE_RULES = QuestionRules("shake-question", "shake.answer_seconds")

class CrashAlarm(
    val sound: suspend () -> Unit,
    val rest: () -> Unit,
)

class CrashQuestion(
    storage: Storage,
    private val crash: StateFlow<Duration?>,
    private val clear: () -> Unit,
    private val settings: StateFlow<SettingValues>,
    private val elapsed: Elapsed,
    private val alarm: CrashAlarm,
    private val now: () -> Instant = Clock.System::now,
    private val rules: QuestionRules = CRASH_RULES,
    private val raise: suspend () -> Unit,
) {
    private val asked = Saved(storage, rules.savedAs, serializer<Instant>())
    private val until = MutableStateFlow<Duration?>(null)
    private val current = MutableStateFlow<CrashStep?>(null)

    val step: StateFlow<CrashStep?> = current.asStateFlow()

    fun answer() {
        clear()
        remember(null)
        until.value = null
        current.value = null
    }

    fun askForHelp() {
        if (until.value != null) until.value = elapsed.now()
    }

    suspend fun run() =
        coroutineScope {
            askAgain()
            launch {
                crash.collect {
                    if (it != null) {
                        remember(now())
                        begin()
                        clear()
                    }
                }
            }
            launch { until.collectLatest { end -> end?.let { count(it) } } }
        }

    private fun askAgain() {
        if (current.value != null) return
        val before = asked.read() ?: return
        val limit = settings.value.wholeNumber("crash.ask_again_minutes").minutes
        if (now() - before in Duration.ZERO..limit) begin() else remember(null)
    }

    private fun begin() {
        val time = settings.value.wholeNumber(rules.answerSeconds).seconds
        current.value = CrashStep.Asking(time.inWholeSeconds.toInt())
        until.value = elapsed.now() + time
    }

    private suspend fun count(end: Duration) {
        if (elapsed.now() < end) {
            coroutineScope {
                val noise =
                    launch {
                        while (elapsed.now() < end) {
                            alarm.sound()
                            delay(settings.value.wholeNumber("crash.repeat_seconds").seconds)
                        }
                    }

                try {
                    waitUntil(end)
                } finally {
                    noise.cancel()
                    alarm.rest()
                }
            }
        }
        raise()
        remember(null)
        current.value = CrashStep.Unanswered
        until.value = null
    }

    private suspend fun waitUntil(end: Duration) {
        while (until.value == end && elapsed.now() < end) {
            val left = end - elapsed.now()
            current.value = CrashStep.Asking(ceil(left / 1.seconds).toInt())
            delay(minOf(left, 1.seconds))
        }
    }

    private fun remember(at: Instant?) {
        try {
            asked.write(at)
        } catch (_: IOException) {
        }
    }
}
