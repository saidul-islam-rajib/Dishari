package platform.app.emergency

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import platform.app.Device
import platform.app.Parts
import platform.app.looks.Symbol
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.SwitchRow
import platform.app.looks.parts.Tiles
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.settings.SettingValues
import platform.app.support.PhonePart
import platform.app.texts.LocalTexts

@Composable
fun HelpSignalsPage(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    onAccount: () -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val session by parts.session.state.collectAsState()
    val contacts by parts.contacts.all.collectAsState()
    val names = contacts.filter { it.state == ContactState.Agreed }.joinToString { it.name }

    DisposableEffect(parts) {
        onDispose {
            parts.shake.trial.close()
            parts.silentSignal.trial.close()
        }
    }

    Page(title = texts.write("app.help_signals"), back = Action(texts.write("app.back"), onClose)) {
        if (!session.isSignedIn) {
            Notice(texts.write("app.help_signals_need_account"), tone = Tone.Warn, icon = "circle-alert") {
                ActionButton(texts.write("app.open_account"), onAccount, kind = ButtonKind.Quiet)
            }
        }
        if (settings.isOn("shake.is_on")) ShakeChoice(device, parts)
        if (settings.isOn("secret.is_on")) SecretChoice(device, parts, settings)
        Group(texts.write("app.help_signals_who")) {
            Words(
                if (names.isEmpty()) {
                    texts.write("app.help_signals_who_team")
                } else {
                    texts.write("app.help_signals_who_names", mapOf("names" to names))
                },
            )
            Help(texts.write("app.help_signals_never_call", mapOf("number" to settings.emergencyNumber())))
        }
    }
}

@Composable
private fun ShakeChoice(
    device: Device,
    parts: Parts,
) {
    val texts = LocalTexts.current
    val preferences by device.preferences.current.collectAsState()
    val isLoud by parts.siren.isOn.collectAsState()
    val canFeel = PhonePart.Motion !in device.parts.missing

    Group(texts.write("app.shake"), help = texts.write("app.shake_help")) {
        SwitchRow(
            texts.write("app.shake_wanted"),
            preferences.shakesForHelp && canFeel,
            canFeel,
            texts.write(if (canFeel) "app.shake_wanted_help" else "app.shake_not_possible"),
        ) { device.preferences.change(preferences.copy(shakesForHelp = it)) }
        SwitchRow(
            texts.write("app.siren"),
            preferences.hasSiren,
            help = texts.write("app.siren_help"),
        ) { device.preferences.change(preferences.copy(hasSiren = it)) }
        if (canFeel) TrialRow(parts.shake.trial, "app.shake_try", "app.shake_try_now")
        ActionButton(
            texts.write(if (isLoud) "app.siren_stop" else "app.siren_try"),
            if (isLoud) parts.siren::stop else parts.siren::start,
            Modifier.fillMaxWidth(),
            ButtonKind.Quiet,
            if (isLoud) "bell-off" else "volume-2",
        )
    }
}

@Composable
private fun SecretChoice(
    device: Device,
    parts: Parts,
    settings: SettingValues,
) {
    val texts = LocalTexts.current
    val preferences by device.preferences.current.collectAsState()
    val counts =
        mapOf(
            "seconds" to settings.wholeNumber("secret.hold_seconds"),
            "presses" to settings.wholeNumber("secret.presses"),
        )
    val write = { sign: SecretSign, end: String -> texts.write("app.secret_${sign.name.lowercase()}$end", counts) }

    Group(texts.write("app.secret"), help = texts.write("app.secret_help")) {
        Tiles(
            parts.silentSignal.signs,
            preferences.secretSign,
            { write(it, "") },
            { Symbol(it.icon) },
        ) {
            parts.silentSignal.trial.close()
            device.preferences.change(preferences.copy(secretSign = it))
        }
        if (preferences.secretSign != SecretSign.None) {
            Words(write(preferences.secretSign, "_help"))
            Help(texts.write("app.secret_internet"))
            TrialRow(parts.silentSignal.trial, "app.secret_try", "app.secret_try_now")
        }
    }
}

@Composable
private fun TrialRow(
    trial: Trial,
    start: String,
    now: String,
) {
    val texts = LocalTexts.current
    val isOpen by trial.isOpen.collectAsState()
    val isPassed by trial.isPassed.collectAsState()

    when {
        isPassed -> Notice(texts.write("app.signal_works"), icon = "check")
        isOpen -> Notice(texts.write(now), tone = Tone.Warn, icon = "clock")
    }
    ActionButton(
        texts.write(if (isOpen) "app.signal_try_end" else start),
        if (isOpen) trial::close else trial::open,
        Modifier.fillMaxWidth(),
        ButtonKind.Quiet,
    )
}
