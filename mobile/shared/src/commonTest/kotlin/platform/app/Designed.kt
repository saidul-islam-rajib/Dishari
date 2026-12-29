package platform.app

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import platform.app.files.BuiltInFiles
import platform.app.looks.AppTheme
import platform.app.looks.Design
import platform.app.looks.Look
import platform.app.looks.SymbolList
import platform.app.looks.TextSize
import platform.app.looks.readDesign
import platform.app.looks.readSymbols

@OptIn(ExperimentalTestApi::class)
fun ComposeUiTest.showDesigned(
    look: Look = Look.Light,
    textSize: TextSize = TextSize.Normal,
    content: @Composable () -> Unit,
) = setContent {
    val read by produceState<Pair<Design, SymbolList>?>(null) {
        value = BuiltInFiles.readDesign() to BuiltInFiles.readSymbols()
    }
    read?.let { (design, symbols) -> AppTheme(design, look, textSize, symbols, "en", content) }
}
