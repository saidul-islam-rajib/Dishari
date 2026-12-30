package platform.app.looks.parts

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import platform.app.looks.Looks

@Composable
fun ProgressLine(
    done: Int,
    all: Int,
) = LinearProgressIndicator(
    progress = { if (all == 0) 0f else done.toFloat() / all },
    Modifier.fillMaxWidth().clearAndSetSemantics {},
    color = Looks.colors.main,
    trackColor = Looks.colors.sunk,
    drawStopIndicator = {},
)
