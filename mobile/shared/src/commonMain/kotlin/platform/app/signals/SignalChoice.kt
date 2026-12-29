package platform.app.signals

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.collectLatest
import platform.app.Device
import platform.app.holemap.DangerType
import platform.app.holemap.MapCopy
import platform.app.looks.Looks
import platform.app.looks.parts.Group
import platform.app.looks.parts.Headline
import platform.app.looks.parts.Help
import platform.app.looks.parts.SwitchRow
import platform.app.looks.parts.Tone
import platform.app.looks.parts.back
import platform.app.looks.parts.ink
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import kotlin.time.Duration.Companion.seconds

@Composable
fun SignalChoice(device: Device) {
    val texts = LocalTexts.current
    val store = device.preferences
    val preferences by store.current.collectAsState()
    val chosen = workingWays(preferences.signals, device.vibration)

    Group(texts.write("app.signals"), help = texts.write("app.signals_help")) {
        SignalWay.entries.filter { it != SignalWay.Vibration || device.vibration.isPossible }.forEach { way ->
            val isOn = way in chosen
            SwitchRow(texts.write("app.signal_${way.name.lowercase()}"), isOn, chosen != setOf(way)) { next ->
                store.change(preferences.copy(signals = if (next) chosen + way else chosen - way))
                if (next && way == SignalWay.Text) device.askForNotices()
            }
        }
    }
}

@Composable
fun DangerChoice(
    device: Device,
    map: MapCopy,
    language: String,
) {
    val texts = LocalTexts.current
    val store = device.preferences
    val preferences by store.current.collectAsState()
    val (minor, serious) =
        map.types.values
            .filter { it.on }
            .partition { it.canBeMuted }

    if (minor.isEmpty() && serious.isEmpty()) return

    Group(texts.write("app.danger_choice")) {
        minor.forEach { type ->
            SwitchRow(type.nameIn(language), type.key !in preferences.muted, true) { next ->
                val muted = if (next) preferences.muted - type.key else preferences.muted + type.key
                store.change(preferences.copy(muted = muted))
            }
        }
        if (serious.isNotEmpty()) {
            Help(texts.write("app.danger_always", mapOf("names" to serious.joinToString { it.nameIn(language) })))
        }
    }
}

@Composable
fun WrittenWarning(
    signals: Signals,
    settings: SettingValues,
) {
    val text by produceState<String?>(null, signals, settings) {
        signals.texts.collectLatest {
            value = it
            delay(settings.wholeNumber("signal.text_seconds").seconds)
            value = null
        }
    }

    text?.let {
        CompositionLocalProvider(LocalContentColor provides Tone.Alarm.ink) {
            Headline(
                it,
                Modifier
                    .fillMaxWidth()
                    .background(Tone.Alarm.back)
                    .padding(Looks.spaces.large)
                    .semantics { liveRegion = LiveRegionMode.Assertive },
            )
        }
    }
}

fun DangerType.warningIn(
    language: String,
    isSeveral: Boolean,
): String? = wordsIn(language)?.let { it.several?.takeIf { isSeveral } ?: it.warning }

fun DangerType.nameIn(language: String): String = wordsIn(language)?.name ?: key
