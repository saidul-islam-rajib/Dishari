package platform.app.riding

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.io.IOException
import kotlinx.serialization.Serializable
import platform.app.settings.SettingValues
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Instant

@Serializable
data class RidePasses(
    val startedAt: Instant,
    val passes: List<Pass> = emptyList(),
) {
    fun count(result: PassResult): Int = passes.count { it.result == result }
}

@Serializable
data class SavedPasses(
    val rides: List<RidePasses> = emptyList(),
)

class PassNotes(
    storage: Storage,
    private val settings: StateFlow<SettingValues>,
    private val clock: Clock = Clock.System,
) {
    private val finished = Saved(storage, "ride-passes", SavedPasses.serializer())
    private val running = Saved(storage, "ride-passes-now", RidePasses.serializer())
    private val current = MutableStateFlow(finished.read()?.rides.orEmpty() + listOfNotNull(running.read()))

    val rides: StateFlow<List<RidePasses>> = current.asStateFlow()

    fun begin() {
        val most = settings.value.wholeNumber("passes.rides_kept")
        val before = current.value.filter { it.passes.isNotEmpty() }.takeLast(most - 1)
        val ride = RidePasses(clock.now())
        current.value = before + ride

        tryTo {
            finished.write(SavedPasses(before))
            running.write(ride)
        }
    }

    fun note(passes: List<Pass>) {
        val ride = current.value.lastOrNull()
        if (passes.isEmpty() || ride == null) return
        val most = settings.value.wholeNumber("passes.most_in_a_ride")
        val next = ride.copy(passes = (ride.passes + passes).takeLast(most))
        current.value = current.value.dropLast(1) + next
        tryTo { running.write(next) }
    }

    fun judge(
        dangers: Set<String>,
        verdict: Verdict,
    ) {
        val ride = current.value.lastOrNull() ?: return
        val next =
            ride.copy(
                passes =
                    ride.passes.map {
                        if (it.dangerId in
                            dangers
                        ) {
                            it.copy(verdict = verdict)
                        } else {
                            it
                        }
                    },
            )
        current.value = current.value.dropLast(1) + next
        tryTo { running.write(next) }
    }

    private fun tryTo(write: () -> Unit) {
        try {
            write()
        } catch (_: IOException) {
        }
    }
}
