package platform.app

import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalLocaleList
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.repeatOnLifecycle
import kotlinx.coroutines.flow.map
import platform.app.agreements.FirstUse
import platform.app.emergency.CrashPage
import platform.app.emergency.CrashStep
import platform.app.emergency.EmergencyPage
import platform.app.looks.AppTheme
import platform.app.shared.LocalPageHelp
import platform.app.shared.PageHelp
import platform.app.shell.Shell
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.chooseLanguage
import platform.app.texts.readTexts

private const val SHELL = "shell"

@Composable
fun App(device: Device) {
    val preferences by device.preferences.current.collectAsState()
    val parts by produceState<Parts?>(null, device) { value = device.open() }

    val owner = LocalLifecycleOwner.current

    parts?.let { ready ->
        val language = chooseLanguage(preferences.language, ready.languages.keys)
        val texts by produceState<Texts?>(null, device, language) { value = device.files.readTexts(language) }

        val given by device.answers.given.collectAsState()
        val access by device.location.state.collectAsState()

        LaunchedEffect(ready) { ready.work.run() }
        LaunchedEffect(ready, owner) {
            owner.repeatOnLifecycle(Lifecycle.State.STARTED) { ready.shake.run(ready.rides.now.map { it != null }) }
        }
        LaunchedEffect(given, access) { device.prepareRide() }
        AppTheme(ready.design, preferences.look, preferences.textSize, ready.symbols, language) {
            Surface {
                texts?.let {
                    CompositionLocalProvider(LocalTexts provides it, LocalPageHelp provides helpPages(device, ready)) {
                        Opening(device, ready, language)
                    }
                }
            }
        }
    }
}

@Composable
private fun helpPages(
    device: Device,
    parts: Parts,
): PageHelp {
    val settings by parts.settings.values.collectAsState()

    return remember(device, parts, settings) {
        PageHelp(
            parts.waiting,
            device.network,
            settings.text("apps.pause_ends"),
            settings.text("apps.store_${device.system.header}"),
        )
    }
}

@Composable
private fun Opening(
    device: Device,
    parts: Parts,
    language: String,
) {
    val given by device.answers.given.collectAsState()
    val next = parts.agreements.firstUse.firstOrNull(given::needs)
    val pages = rememberSaveableStateHolder()
    var isEmergency by rememberSaveable { mutableStateOf(false) }
    val onEmergency = { isEmergency = true }

    val crash by parts.crash.step.collectAsState()
    val step = crash
    val shaken by parts.shakeQuestion.step.collectAsState()
    val shake = shaken

    when {
        step is CrashStep.Asking -> {
            CrashPage(parts, parts.crash, "app.crash", step.secondsLeft)
        }

        shake is CrashStep.Asking -> {
            CrashPage(parts, parts.shakeQuestion, "app.shaken", shake.secondsLeft)
        }

        step == CrashStep.Unanswered -> {
            EmergencyPage(device, parts, language, parts.crash::answer)
        }

        shake == CrashStep.Unanswered -> {
            EmergencyPage(device, parts, language, parts.shakeQuestion::answer)
        }

        isEmergency -> {
            EmergencyPage(device, parts, language) { isEmergency = false }
        }

        next == null -> {
            pages.SaveableStateProvider(SHELL) { Shell(device, parts, language, onEmergency) }
        }

        else -> {
            FirstUse(parts.agreements, next, language, onEmergency) { device.answer(next, it, language) }
        }
    }
}

@Composable
private fun chooseLanguage(
    chosen: String?,
    known: Set<String>,
): String = chooseLanguage(listOf(chosen) + LocalLocaleList.current.map { it.language }, known.toList())
