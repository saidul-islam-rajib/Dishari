package platform.app

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import platform.app.files.AppFiles
import platform.app.files.BuiltInFiles
import platform.app.shell.Shell
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.readTexts

@Composable
fun App(files: AppFiles = BuiltInFiles) {
    val texts by produceState<Texts?>(null, files) { value = files.readTexts() }

    MaterialTheme {
        Surface {
            texts?.let { CompositionLocalProvider(LocalTexts provides it) { Shell() } }
        }
    }
}
