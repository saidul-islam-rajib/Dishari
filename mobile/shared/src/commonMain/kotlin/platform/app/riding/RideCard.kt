package platform.app.riding

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import platform.app.Device
import platform.app.Parts
import platform.app.agreements.LOCATION
import platform.app.answer
import platform.app.location.Access
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import kotlin.time.Duration.Companion.seconds

@Composable
fun RideCard(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
) {
    val texts = LocalTexts.current
    val ride by parts.rides.now.collectAsState()

    Column(
        Modifier
            .fillMaxWidth()
            .heightIn(max = 280.dp)
            .verticalScroll(rememberScrollState())
            .padding(horizontal = 24.dp, vertical = 8.dp),
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        val now = ride

        if (now == null) {
            BeforeRide(device, parts, settings, language)
        } else {
            State(texts.write(now.moment.state.text))
            OutlinedButton(parts.rides::stop) { Text(texts.write("app.ride_end")) }
        }
    }
}

@Composable
private fun BeforeRide(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
) {
    val texts = LocalTexts.current
    val scope = rememberCoroutineScope()
    var isTrying by remember { mutableStateOf(false) }
    var check by remember { mutableStateOf(device.checkRide(parts)) }

    LaunchedEffect(device, parts, settings) {
        while (true) {
            check = device.checkRide(parts)
            delay(settings.number("ride.check_seconds").seconds)
        }
    }

    State(texts.write(if (check.canWarn) "app.ride_waiting" else "app.ride_not_ready"))
    check.troubles.forEach { trouble ->
        Text(texts.write("app.trouble_${trouble.name.lowercase()}"))

        if (trouble.canFix) {
            TextButton({
                device.fix(trouble, parts, language)
                check = device.checkRide(parts)
            }) { Text(texts.write("app.fix_${trouble.name.lowercase()}")) }
        }
    }
    check.listener?.let { Text(texts.write("app.sound_goes_to", mapOf("device" to it))) }
    OutlinedButton(
        {
            scope.launch {
                isTrying = true
                parts.signals.tryOut(texts.write("app.test_warning"))
                isTrying = false
            }
        },
        enabled = !isTrying,
    ) { Text(texts.write("app.test_signals")) }
}

@Composable
private fun State(text: String) =
    Text(
        text,
        Modifier.semantics { liveRegion = LiveRegionMode.Polite },
        style = MaterialTheme.typography.titleMedium,
    )

private fun Device.fix(
    trouble: Trouble,
    parts: Parts,
    language: String,
) {
    when (trouble) {
        Trouble.NoAgreement -> {
            parts.agreements.firstUse
                .firstOrNull { it.key == LOCATION }
                ?.let { answer(it, true, language) }
        }

        Trouble.NoLocationRight -> {
            if (location.state.value == Access.NotAsked) location.ask() else location.openPhoneSettings()
        }

        Trouble.RoughLocation -> {
            location.openPhoneSettings()
        }

        Trouble.StoppedBefore -> {
            parts.rides.forgetStop()
        }

        else -> {
            phone.openSettings(trouble)
        }
    }
}
