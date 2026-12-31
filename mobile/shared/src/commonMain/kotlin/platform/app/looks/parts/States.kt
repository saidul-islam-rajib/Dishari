package platform.app.looks.parts

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import platform.app.looks.Looks
import platform.app.looks.Symbol

@Composable
fun Stand(
    icon: String,
    title: String,
    help: String,
    modifier: Modifier = Modifier,
    tone: Tone = Tone.Warn,
    actions: @Composable ColumnScope.() -> Unit = {},
) = Column(
    modifier.fillMaxWidth().padding(vertical = Looks.spaces.large),
    verticalArrangement = Arrangement.spacedBy(Looks.spaces.normal),
) {
    Box(
        Modifier.size(Looks.spaces.vast).clip(CircleShape).background(tone.back),
        contentAlignment = Alignment.Center,
    ) { Symbol(icon, color = tone.ink) }
    Column(
        Modifier.semantics(mergeDescendants = false) { liveRegion = LiveRegionMode.Polite },
        verticalArrangement = Arrangement.spacedBy(Looks.spaces.small),
    ) {
        GroupTitle(title)
        Help(help)
    }
    actions()
}

private val shapes = listOf(0.7f, 1f, 0.85f)

@Composable
fun Bones(modifier: Modifier = Modifier) =
    Column(modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(Looks.spaces.medium)) {
        shapes.forEach { width -> Bone(Modifier.fillMaxWidth(width).height(Looks.spaces.large)) }
        Bone(Modifier.fillMaxWidth().height(Looks.spaces.vast))
    }

@Composable
private fun Bone(modifier: Modifier) = Box(modifier.clip(MaterialTheme.shapes.small).background(Looks.colors.sunk))

@Composable
fun EmptyPlace(
    text: String,
    modifier: Modifier = Modifier,
    icon: String = "info",
) = Panel(modifier, Tone.Sunk) {
    Row(
        horizontalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Symbol(icon, color = Looks.colors.soft)
        Help(text, Modifier.weight(1f))
    }
}
