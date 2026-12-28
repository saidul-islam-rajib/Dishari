package platform.app

import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.ui.platform.LocalLocaleList
import platform.app.files.AppFiles
import platform.app.files.BuiltInFiles
import platform.app.looks.AppTheme
import platform.app.looks.Theme
import platform.app.looks.readTheme
import platform.app.settings.MemoryPreferences
import platform.app.settings.PreferenceStore
import platform.app.shell.Shell
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.chooseLanguage
import platform.app.texts.listLanguages
import platform.app.texts.nameLanguages
import platform.app.texts.readTexts

private class BuiltIn(
    val theme: Theme,
    val languages: Map<String, String>,
)

@Composable
fun App(
    files: AppFiles = BuiltInFiles,
    store: PreferenceStore = remember { MemoryPreferences() },
) {
    val preferences by store.current.collectAsState()
    val builtIn by produceState<BuiltIn?>(null, files) { value = BuiltIn(files.readTheme(), files.nameLanguages()) }
    val phoneLanguages = LocalLocaleList.current.map { it.language }
    val texts by produceState<Texts?>(null, files, preferences.language, phoneLanguages) {
        val language = chooseLanguage(listOf(preferences.language) + phoneLanguages, files.listLanguages())
        value = files.readTexts(language)
    }

    builtIn?.let { ready ->
        AppTheme(ready.theme, preferences.look, preferences.textSize) {
            Surface {
                texts?.let {
                    CompositionLocalProvider(LocalTexts provides it) { Shell(store, ready.languages) }
                }
            }
        }
    }
}
