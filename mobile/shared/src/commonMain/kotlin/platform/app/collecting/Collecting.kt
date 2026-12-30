package platform.app.collecting

import kotlinx.coroutines.flow.StateFlow
import platform.app.agreements.Agreement
import platform.app.agreements.Agreements
import platform.app.agreements.Answers
import platform.app.holemap.Place
import platform.app.riding.Sun
import platform.app.settings.SettingValues
import kotlin.time.Clock

const val RECORD_RIDES = "rides.record"

enum class CollectState {
    Hidden,
    RulesNeeded,
    TooDark,
    NoLocation,
    Ready,
    Recording,
}

class Collecting(
    private val recorder: RideRecorder,
    private val rights: StateFlow<Set<String>>,
    private val answers: Answers,
    agreements: Agreements,
    private val settings: StateFlow<SettingValues>,
    private val findPlace: () -> Place?,
    private val isLocated: () -> Boolean = { true },
    private val clock: Clock = Clock.System,
) {
    val film: StateFlow<FilmState> get() = recorder.film

    val isRecording: StateFlow<Boolean> get() = recorder.isWanted

    val rules: List<Agreement> = agreements.all.filter { it.permission == RECORD_RIDES }

    fun findState(): CollectState =
        when {
            recorder.isWanted.value -> CollectState.Recording
            !recorder.isPossible || RECORD_RIDES !in rights.value -> CollectState.Hidden
            !isLocated() -> CollectState.NoLocation
            isDark() -> CollectState.TooDark
            findNextRule() != null -> CollectState.RulesNeeded
            else -> CollectState.Ready
        }

    fun findNextRule(): Agreement? = rules.firstOrNull { !answers.given.value.accepts(it) }

    fun accept(
        rule: Agreement,
        language: String,
    ) = answers.give(rule, true, language)

    suspend fun start(): Boolean = findState() == CollectState.Ready && recorder.start()

    fun stop() = recorder.stop()

    private fun isDark(): Boolean {
        val place = findPlace() ?: return false
        return Sun.heightAt(place, clock.now()) < settings.value.number("collecting.least_sun_degrees")
    }
}
