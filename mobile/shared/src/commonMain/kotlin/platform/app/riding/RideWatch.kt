package platform.app.riding

import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.emptyFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull
import platform.app.settings.SettingValues
import platform.app.signals.Signals
import kotlin.time.Duration
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

fun interface LocationSource {
    fun fixes(every: Duration): Flow<Fix>
}

object NoLocations : LocationSource {
    override fun fixes(every: Duration): Flow<Fix> = emptyFlow()
}

class RideWatch(
    private val rides: RideKeeper,
    private val source: LocationSource,
    private val settings: StateFlow<SettingValues>,
    private val signals: Signals,
    private val alongside: suspend () -> Unit = {},
) {
    private val asked = MutableStateFlow(0)

    fun waitLonger() = asked.update { it + 1 }

    suspend fun run() =
        coroutineScope {
            val work =
                launch {
                    launch { asked.collect { source.fixes(readEvery()).collect(rides::take) } }
                    launch { rides.warnings.collect { rides.count(signals.play(it)) } }
                    launch { rides.news.collect { signals.tellNews(it) } }
                    launch { signals.keepReady() }
                    launch { rides.run() }
                    launch { alongside() }
                }

            try {
                waitForEnd()
            } finally {
                work.cancel()
                signals.release()
            }
        }

    private fun readEvery() = settings.value.number("position.every_seconds").seconds

    private suspend fun waitForEnd() {
        do {
            rides.now.first { it == null }
            val turn = asked.value
            val goesOn =
                withTimeoutOrNull(settings.value.number("ride.wait_minutes").minutes) {
                    combine(rides.now, asked) { ride, count -> ride != null || count != turn }.first { it }
                }
        } while (goesOn != null)
    }
}
