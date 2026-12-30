package platform.app.signals

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.withTimeoutOrNull
import platform.app.collecting.FilmNews
import platform.app.holemap.MapCopy
import platform.app.riding.RideNews
import platform.app.riding.Warning
import platform.app.riding.WarningKind
import platform.app.settings.Preferences
import platform.app.settings.SettingValues
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

enum class SignalWay { Voice, Text, Vibration }

enum class Delivery { Given, Replaced, Lost }

enum class VibrationLevel { Serious, Minor, Short }

interface Voice {
    val isReady: Boolean

    val canSpeak: Boolean

    fun prepare(language: String)

    suspend fun say(
        text: String,
        within: Duration,
    ): Boolean

    fun beep(): Boolean

    fun release()

    fun beLoud(share: Double) = Unit

    fun beNormal() = Unit

    fun startSiren(): Boolean = false

    fun stopSiren() = Unit
}

interface Vibration {
    val isPossible: Boolean

    fun vibrate(onAndOff: List<Duration>)
}

object NoVoice : Voice {
    override val isReady = true

    override val canSpeak = false

    override fun prepare(language: String) = Unit

    override suspend fun say(
        text: String,
        within: Duration,
    ) = false

    override fun beep() = false

    override fun release() = Unit
}

object NoVibration : Vibration {
    override val isPossible = false

    override fun vibrate(onAndOff: List<Duration>) = Unit
}

class Signals(
    private val voice: Voice,
    private val vibration: Vibration,
    private val settings: StateFlow<SettingValues>,
    private val preferences: StateFlow<Preferences>,
    private val map: StateFlow<MapCopy>,
    private val findText: suspend (String) -> String,
    private val findLanguage: () -> String,
) {
    private var isKept = false
    private val written = MutableSharedFlow<String>(extraBufferCapacity = MOST_WAITING)

    val texts: SharedFlow<String> = written.asSharedFlow()

    val hasNoVoice: Boolean get() = isKept && voice.isReady && !voice.canSpeak

    suspend fun keepReady() {
        isKept = true
        preferences.map { findLanguage() }.distinctUntilChanged().collect(voice::prepare)
    }

    fun release() {
        isKept = false
        voice.release()
    }

    suspend fun tryOut(text: String) {
        wake()
        tell(text, VibrationLevel.Serious)

        if (!isKept) {
            delay(settings.value.number("warning.speech_seconds").seconds)
            if (!isKept) voice.release()
        }
    }

    suspend fun alarm(key: String) {
        vibrate(VibrationLevel.Serious)
        wake()
        voice.beLoud(settings.value.number("crash.loudness"))
        sayOrReplace(findText(key), null)
    }

    fun rest() {
        voice.beNormal()
        if (!isKept) voice.release()
    }

    private suspend fun wake() {
        if (isKept || voice.isReady) return
        voice.prepare(findLanguage())
        withTimeoutOrNull(settings.value.number("signal.ready_seconds").seconds) {
            while (!voice.isReady) delay(readTime("signal.pause_ms"))
        }
    }

    suspend fun play(warning: Warning): Delivery {
        val type = map.value.types[warning.type] ?: return Delivery.Lost
        val text = type.warningIn(findLanguage(), warning.isSeveral) ?: return Delivery.Lost
        val level = if (type.canBeMuted) VibrationLevel.Minor else VibrationLevel.Serious

        return when (warning.kind) {
            WarningKind.Full -> tell(text, level)
            WarningKind.Repeat -> tellShortly()
            WarningKind.Late -> vibrate(VibrationLevel.Short)
        }
    }

    suspend fun tellNews(news: RideNews) = tellNews(news.text)

    suspend fun tellNews(news: FilmNews) {
        tellNews(news.text)
    }

    private suspend fun tellNews(key: String) = tell(findText(key), VibrationLevel.Short)

    suspend fun tell(
        text: String,
        level: VibrationLevel,
    ): Delivery {
        val ways = workingWays(preferences.value.signals, vibration)
        val seen = SignalWay.Text in ways && written.tryEmit(text)
        val felt = SignalWay.Vibration in ways && vibrate(level) == Delivery.Given
        val heard = if (SignalWay.Voice in ways) sayOrReplace(text, level.takeUnless { felt }) else Delivery.Lost
        return if (heard == Delivery.Lost && (seen || felt)) Delivery.Given else heard
    }

    private fun tellShortly(): Delivery {
        val ways = workingWays(preferences.value.signals, vibration)
        val isHeard = SignalWay.Voice in ways && voice.beep()
        val needsVibration = SignalWay.Vibration in ways || (SignalWay.Voice in ways && !isHeard)
        val isFelt = needsVibration && vibrate(VibrationLevel.Short) == Delivery.Given
        return if (isFelt || isHeard || SignalWay.Text in ways) Delivery.Given else Delivery.Lost
    }

    private suspend fun sayOrReplace(
        text: String,
        level: VibrationLevel?,
    ): Delivery =
        when {
            voice.canSpeak && voice.say(text, readTime("signal.longest_delay_ms")) -> Delivery.Given
            voice.beep() -> Delivery.Replaced
            level != null && vibrate(level) == Delivery.Given -> Delivery.Replaced
            else -> Delivery.Lost
        }

    private fun vibrate(level: VibrationLevel): Delivery {
        if (!vibration.isPossible) return Delivery.Lost
        vibration.vibrate(patternOf(level))
        return Delivery.Given
    }

    private fun patternOf(level: VibrationLevel): List<Duration> {
        val long = readTime("signal.long_ms")
        val short = readTime("signal.short_ms")
        val pause = readTime("signal.pause_ms")

        return when (level) {
            VibrationLevel.Serious -> listOf(long, pause, long, pause, long)
            VibrationLevel.Minor -> listOf(short, pause, short)
            VibrationLevel.Short -> listOf(short)
        }
    }

    private fun readTime(key: String) = settings.value.wholeNumber(key).milliseconds

    private companion object {
        const val MOST_WAITING = 4
    }
}

fun workingWays(
    chosen: Set<SignalWay>,
    vibration: Vibration,
): Set<SignalWay> =
    chosen
        .filterTo(mutableSetOf()) { it != SignalWay.Vibration || vibration.isPossible }
        .ifEmpty { setOf(SignalWay.Voice) }
