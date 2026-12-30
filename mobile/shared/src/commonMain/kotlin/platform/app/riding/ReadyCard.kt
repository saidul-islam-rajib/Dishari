package platform.app.riding

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import platform.app.Device
import platform.app.Parts
import platform.app.agreements.LOCATION
import platform.app.answer
import platform.app.location.Access
import platform.app.looks.Looks
import platform.app.looks.Symbol
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Help
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Tone
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import kotlin.time.Duration.Companion.seconds

@Composable
fun ReadyCard(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    onReport: () -> Unit,
    onCorrect: () -> Unit,
) {
    val texts = LocalTexts.current
    val scope = rememberCoroutineScope()
    val preferences by device.preferences.current.collectAsState()
    var isTrying by remember { mutableStateOf(false) }
    var check by remember { mutableStateOf(device.checkRide(parts)) }

    LaunchedEffect(device, parts, settings) {
        while (true) {
            check = device.checkRide(parts)
            delay(settings.number("ride.check_seconds").seconds)
        }
    }

    State(check.canWarn)
    FlowRow(
        horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
        verticalArrangement = Arrangement.spacedBy(Looks.spaces.small),
    ) {
        ReportButton(onReport)
        ActionButton(
            texts.write("app.test_signals"),
            {
                scope.launch {
                    isTrying = true
                    parts.signals.tryOut(texts.write("app.test_warning"))
                    isTrying = false
                }
            },
            kind = ButtonKind.Quiet,
            icon = "volume-2",
            enabled = !isTrying,
        )
        ActionButton(texts.write("app.correct"), onCorrect, kind = ButtonKind.Quiet, icon = "map-pin")
    }
    check.listener?.let { Help(texts.write("app.sound_goes_to", mapOf("device" to it))) }
    check.troubles.forEach { trouble ->
        val key = trouble.name.lowercase()

        Notice(texts.write("app.trouble_$key"), tone = Tone.Warn, icon = "circle-alert") {
            if (trouble.canFix) {
                ActionButton(texts.write("app.fix_$key"), {
                    device.fix(trouble, parts, language)
                    check = device.checkRide(parts)
                }, kind = ButtonKind.Quiet)
            }
        }
    }
    TravelChoice(device.preferences, settings)
    SafetyCard(parts.safety, preferences.checksSafety)
}

@Composable
fun ReportButton(onReport: () -> Unit) =
    ActionButton(
        LocalTexts.current.write("app.report"),
        onReport,
        kind = ButtonKind.Warn,
        icon = "triangle-alert",
    )

@Composable
private fun State(canWarn: Boolean) =
    Row(
        horizontalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Symbol(
            if (canWarn) "shield-check" else "circle-alert",
            color = if (canWarn) Looks.colors.main else Looks.colors.onWarnSoft,
        )
        GroupTitle(
            LocalTexts.current.write(if (canWarn) "app.ride_waiting" else "app.ride_not_ready"),
            Modifier.weight(1f).semantics { liveRegion = LiveRegionMode.Polite },
        )
    }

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
