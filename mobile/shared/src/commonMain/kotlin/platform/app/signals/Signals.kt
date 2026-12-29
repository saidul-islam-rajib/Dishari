package platform.app.signals

import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import platform.app.holemap.MapCopy
import platform.app.riding.Warning
import platform.app.riding.WarningKind
import platform.app.settings.Preferences
import platform.app.settings.SettingValues
import platform.app.texts.DEFAULT_LANGUAGE
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds

enum class SignalWay { Voice, Text, Vibration }

enum class VibrationLevel { Serious, Minor, Short }

interface Voice {
    val canSpeak: Boolean

    fun prepare(language: String)

    suspend fun say(
        text: String,
        within: Duration,
    ): Boolean

    fun beep(): Boolean

    fun release()
}

interface Vibration {
    val isPossible: Boolean

    fun vibrate(onAndOff: List<Duration>)
}

object NoVoice : Voice {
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
    private val findLanguage: () -> String,
) {
    private val written = MutableSharedFlow<String>(extraBufferCapacity = MOST_WAITING)

    val texts: SharedFlow<String> = written.asSharedFlow()

    suspend fun keepReady() = preferences.map { findLanguage() }.distinctUntilChanged().collect(voice::prepare)

    fun release() = voice.release()

    suspend fun play(warning: Warning) {
        val type = map.value.types[warning.type] ?: return
        val words = type.texts[findLanguage()] ?: type.texts[DEFAULT_LANGUAGE] ?: return
        val text = words.several?.takeIf { warning.isSeveral } ?: words.warning
        val level = if (type.canBeMuted) VibrationLevel.Minor else VibrationLevel.Serious

        when (warning.kind) {
            WarningKind.Full -> tell(text, level)
            WarningKind.Repeat -> tellShortly()
            WarningKind.Late -> vibrate(VibrationLevel.Short)
        }
    }

    suspend fun tell(
        text: String,
        level: VibrationLevel,
    ) {
        val ways = workingWays()
        if (SignalWay.Text in ways) written.emit(text)
        if (SignalWay.Vibration in ways) vibrate(level)
        if (SignalWay.Voice in ways && !sayOrBeep(text) && SignalWay.Vibration !in ways) vibrate(level)
    }

    private fun tellShortly() {
        val ways = workingWays()
        val isHeard = SignalWay.Voice in ways && voice.beep()
        if (SignalWay.Vibration in ways || (SignalWay.Voice in ways && !isHeard)) vibrate(VibrationLevel.Short)
    }

    private suspend fun sayOrBeep(text: String): Boolean =
        (voice.canSpeak && voice.say(text, readTime("signal.longest_delay_ms"))) || voice.beep()

    private fun workingWays(): Set<SignalWay> {
        val chosen =
            preferences.value.signals.filterTo(mutableSetOf()) {
                it != SignalWay.Vibration ||
                    vibration.isPossible
            }
        return chosen.ifEmpty { setOf(SignalWay.Voice) }
    }

    private fun vibrate(level: VibrationLevel) {
        if (vibration.isPossible) vibration.vibrate(patternOf(level))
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
