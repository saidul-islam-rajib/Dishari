package platform.app.signals

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.collectLatest
import platform.app.Device
import platform.app.holemap.DangerType
import platform.app.holemap.MapCopy
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import kotlin.time.Duration.Companion.seconds

@Composable
fun SignalChoice(device: Device) {
    val texts = LocalTexts.current
    val store = device.preferences
    val preferences by store.current.collectAsState()
    val chosen = workingWays(preferences.signals, device.vibration)

    Column {
        Title("app.signals")
        Text(texts.write("app.signals_help"))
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

    Column {
        Title("app.danger_choice")
        minor.forEach { type ->
            SwitchRow(type.nameIn(language), type.key !in preferences.muted, true) { next ->
                val muted = if (next) preferences.muted - type.key else preferences.muted + type.key
                store.change(preferences.copy(muted = muted))
            }
        }
        if (serious.isNotEmpty()) {
            Text(texts.write("app.danger_always", mapOf("names" to serious.joinToString { it.nameIn(language) })))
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
        Text(
            it,
            Modifier
                .fillMaxWidth()
                .background(MaterialTheme.colorScheme.error)
                .padding(24.dp)
                .semantics { liveRegion = LiveRegionMode.Assertive },
            color = MaterialTheme.colorScheme.onError,
            style = MaterialTheme.typography.headlineLarge,
        )
    }
}

fun DangerType.warningIn(
    language: String,
    isSeveral: Boolean,
): String? = wordsIn(language)?.let { it.several?.takeIf { isSeveral } ?: it.warning }

fun DangerType.nameIn(language: String): String = wordsIn(language)?.name ?: key

@Composable
private fun Title(key: String) =
    Text(
        LocalTexts.current.write(key),
        Modifier.semantics { heading() },
        style = MaterialTheme.typography.titleMedium,
    )

@Composable
fun SwitchRow(
    name: String,
    isOn: Boolean,
    canChange: Boolean,
    onChange: (Boolean) -> Unit,
) = Row(
    Modifier
        .fillMaxWidth()
        .heightIn(min = 48.dp)
        .toggleable(isOn, canChange, Role.Switch, onValueChange = onChange),
    horizontalArrangement = Arrangement.spacedBy(12.dp),
    verticalAlignment = Alignment.CenterVertically,
) {
    Text(name, Modifier.weight(1f))
    Switch(isOn, onCheckedChange = null, enabled = canChange)
}
