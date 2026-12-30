package platform.app.money

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.semantics
import platform.app.looks.Looks
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Words
import platform.app.texts.LocalTexts

@Composable
internal fun Line(line: PaperLine) =
    Row(
        Modifier.fillMaxWidth().semantics(mergeDescendants = true) {},
        horizontalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
    ) {
        if (line.isSum) {
            Strong(line.name, Modifier.weight(1f))
        } else {
            Words(line.name, Modifier.weight(1f))
        }
        Strong(line.value)
    }

@Composable
internal fun Line(
    name: String,
    value: String,
    isSum: Boolean = false,
) = Line(PaperLine(LocalTexts.current.write(name), value, isSum))
