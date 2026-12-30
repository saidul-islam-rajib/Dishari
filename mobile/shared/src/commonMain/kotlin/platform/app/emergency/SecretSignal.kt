package platform.app.emergency

import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.emptyFlow
import kotlinx.coroutines.launch
import platform.app.riding.Elapsed
import platform.app.settings.Preferences
import platform.app.settings.SettingValues
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds

enum class SecretSign(
    val icon: String,
) {
    None("x"),
    HoldMap("map"),
    VolumeDown("volume-1"),
}

interface VolumeKeys {
    val exist: Boolean

    val presses: Flow<Unit>
}

object NoVolumeKeys : VolumeKeys {
    override val exist = false

    override val presses: Flow<Unit> = emptyFlow()
}

class Trial {
    private val opened = MutableStateFlow(false)
    private val passed = MutableStateFlow(false)

    val isOpen: StateFlow<Boolean> = opened.asStateFlow()

    val isPassed: StateFlow<Boolean> = passed.asStateFlow()

    fun open() {
        passed.value = false
        opened.value = true
    }

    fun close() {
        opened.value = false
        passed.value = false
    }

    fun pass(): Boolean {
        if (opened.value) passed.value = true
        return opened.value
    }
}

class SecretSignal(
    private val keys: VolumeKeys,
    private val settings: StateFlow<SettingValues>,
    private val preferences: StateFlow<Preferences>,
    private val elapsed: Elapsed,
    private val raise: suspend () -> Unit,
) {
    private val seen = Channel<Unit>(Channel.CONFLATED)
    private var presses = emptyList<Duration>()

    val trial = Trial()

    val signs: List<SecretSign> get() = SecretSign.entries.filter { it != SecretSign.VolumeDown || keys.exist }

    fun hold() = notice(SecretSign.HoldMap)

    suspend fun run() =
        coroutineScope {
            launch { keys.presses.collect { press() } }
            for (sign in seen) raise()
        }

    private fun press() {
        val now = elapsed.now()
        val within = settings.value.wholeNumber("secret.press_seconds").seconds
        presses = presses.filter { now - it <= within } + now

        if (presses.size >= settings.value.wholeNumber("secret.presses")) {
            presses = emptyList()
            notice(SecretSign.VolumeDown)
        }
    }

    private fun notice(sign: SecretSign) {
        if (preferences.value.secretSign != sign || !settings.value.isOn("secret.is_on")) return
        if (!trial.pass()) seen.trySend(Unit)
    }
}
