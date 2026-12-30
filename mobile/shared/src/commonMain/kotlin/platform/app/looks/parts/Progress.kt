package platform.app.looks.parts

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import platform.app.looks.Looks

@Composable
fun ProgressLine(
    done: Number,
    all: Number,
) = LinearProgressIndicator(
    progress = { if (all.toDouble() == 0.0) 0f else (done.toDouble() / all.toDouble()).toFloat() },
    Modifier.fillMaxWidth().clearAndSetSemantics {},
    color = Looks.colors.main,
    trackColor = Looks.colors.sunk,
    drawStopIndicator = {},
)
