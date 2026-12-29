package platform.app

import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.platform.LocalLocaleList
import platform.app.agreements.FirstUse
import platform.app.looks.AppTheme
import platform.app.shell.Shell
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.chooseLanguage
import platform.app.texts.readTexts

@Composable
fun App(device: Device) {
    val preferences by device.preferences.current.collectAsState()
    val parts by produceState<Parts?>(null, device) { value = device.open() }

    parts?.let { ready ->
        val language = chooseLanguage(preferences.language, ready.languages.keys)
        val texts by produceState<Texts?>(null, device, language) { value = device.files.readTexts(language) }

        val given by device.answers.given.collectAsState()
        val access by device.location.state.collectAsState()

        LaunchedEffect(ready) { ready.work.run() }
        LaunchedEffect(given, access) { device.prepareRide() }
        AppTheme(ready.design, preferences.look, preferences.textSize, ready.symbols, language) {
            Surface {
                texts?.let { CompositionLocalProvider(LocalTexts provides it) { Opening(device, ready, language) } }
            }
        }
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

    if (next == null) {
        Shell(device, parts, language)
    } else {
        FirstUse(parts.agreements, next, language) { device.answer(next, it, language) }
    }
}

@Composable
private fun chooseLanguage(
    chosen: String?,
    known: Set<String>,
): String = chooseLanguage(listOf(chosen) + LocalLocaleList.current.map { it.language }, known.toList())
