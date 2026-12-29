package platform.app.collecting

import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import kotlinx.coroutines.selects.select
import kotlinx.coroutines.withContext
import kotlinx.io.IOException
import platform.app.riding.Elapsed
import platform.app.riding.PhoneState
import platform.app.riding.RideKeeper
import platform.app.settings.SettingValues
import kotlin.time.Clock
import kotlin.time.Duration.Companion.seconds

enum class FilmState(
    val isProblem: Boolean = true,
) {
    Off(false),
    Starting(false),
    Filming(false),
    NotAllowed,
    LowBattery,
    TooHot,
    PhoneFull,
    CameraBusy,
    ;

    val text: String get() = "app.film_${name.lowercase()}"
}

enum class FilmNews(
    val text: String,
) {
    Stopped("app.film_news_stopped"),
    Back("app.film_news_back"),
}

class RideRecorder(
    private val camera: FilmCamera,
    private val motion: MotionSource,
    private val shelf: RideShelf,
    private val rides: RideKeeper,
    private val phone: PhoneState,
    private val settings: StateFlow<SettingValues>,
    private val elapsed: Elapsed,
    private val keepReady: () -> Unit = {},
    private val tell: suspend (FilmNews) -> Unit = {},
    private val clock: Clock = Clock.System,
    private val findOwner: () -> String? = { null },
    private val onEnd: () -> Unit = {},
) {
    private val wanted = MutableStateFlow(false)
    private val current = MutableStateFlow(FilmState.Off)

    val isPossible: Boolean get() = camera.isPossible

    val isWanted: StateFlow<Boolean> = wanted.asStateFlow()

    val film: StateFlow<FilmState> = current.asStateFlow()

    suspend fun start(): Boolean {
        if (!camera.askRight()) {
            current.value = FilmState.NotAllowed
            return false
        }

        current.value = FilmState.Starting
        rides.start()
        wanted.value = true
        keepReady()
        return true
    }

    fun stop() {
        wanted.value = false
    }

    suspend fun run() {
        shelf.repair()
        onEnd()

        try {
            wanted.collectLatest { if (it) record() }
        } finally {
            stop()
        }
    }

    private suspend fun record() {
        try {
            val book = shelf.begin(clock.now(), elapsed.now(), BumpRules.from(settings.value), findOwner())
            coroutineScope {
                launch { motion.samples().collect(book::take) }
                launch { filmParts(book) }
                launch { tellNews() }
                rides.now.first { it == null }
                stop()
            }
        } catch (_: IOException) {
            stop()
        } finally {
            withContext(NonCancellable) { finish() }
        }
    }

    private suspend fun finish() {
        camera.close()

        try {
            shelf.end(clock.now())
            onEnd()
        } catch (_: IOException) {
        }

        current.value = FilmState.Off
    }

    private suspend fun tellNews() {
        var hasStopped = false

        current.collect {
            if (it in STOPS && !hasStopped) {
                hasStopped = true
                tell(FilmNews.Stopped)
            } else if (it == FilmState.Filming && hasStopped) {
                hasStopped = false
                tell(FilmNews.Back)
            }
        }
    }

    private suspend fun filmParts(book: RideBook) {
        while (true) {
            val trouble = findTrouble()

            if (trouble != null) {
                current.value = trouble
                camera.close()
                delay(checkEvery())
            } else if (filmPart(book) == FilmEnd.Interrupted && findTrouble() == null) {
                current.value = FilmState.CameraBusy
                delay(checkEvery())
            }
        }
    }

    private suspend fun filmPart(book: RideBook): FilmEnd =
        coroutineScope {
            val path = book.nameNextPart(camera.ending)
            val filming =
                async {
                    try {
                        camera.film(path, FilmPlan.from(settings.value)) {
                            book.startPart(path, elapsed.now())
                            current.value = FilmState.Filming
                        }
                    } finally {
                        book.endPart(path, elapsed.now())
                    }
                }
            val trouble = async { waitForTrouble() }

            select {
                filming.onAwait { it }
                trouble.onAwait { FilmEnd.Interrupted }
            }.also {
                filming.cancel()
                trouble.cancel()
            }
        }

    private suspend fun waitForTrouble() {
        while (findTrouble() == null) delay(checkEvery())
    }

    private fun findTrouble(): FilmState? =
        when {
            isBatteryLow() -> FilmState.LowBattery

            phone.isTooHot() -> FilmState.TooHot

            phone.readFreeMegabytes(
                shelf.path,
            ) < settings.value.number("collecting.least_free_mb") -> FilmState.PhoneFull

            else -> null
        }

    private fun isBatteryLow(): Boolean =
        phone.readBattery()?.let { it <= settings.value.wholeNumber("collecting.least_battery_percent") } ?: false

    private fun checkEvery() = settings.value.number("collecting.check_seconds").seconds

    private companion object {
        val STOPS = setOf(FilmState.LowBattery, FilmState.TooHot, FilmState.PhoneFull, FilmState.CameraBusy)
    }
}
