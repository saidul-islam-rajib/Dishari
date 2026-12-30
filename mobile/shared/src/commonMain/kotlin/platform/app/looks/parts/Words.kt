package platform.app.looks.parts

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import platform.app.looks.Looks

@Composable
fun Headline(
    text: String,
    modifier: Modifier = Modifier,
) = Text(text, modifier.semantics { heading() }, style = Looks.letters.headline)

@Composable
fun PageTitle(
    text: String,
    modifier: Modifier = Modifier,
) = Text(text, modifier.semantics { heading() }, style = Looks.letters.heading)

@Composable
fun GroupTitle(
    text: String,
    modifier: Modifier = Modifier,
) = Text(text, modifier.semantics { heading() }, style = Looks.letters.title)

@Composable
fun Words(
    text: String,
    modifier: Modifier = Modifier,
) = Text(text, modifier, style = Looks.letters.large)

@Composable
fun Strong(
    text: String,
    modifier: Modifier = Modifier,
    color: Color = Color.Unspecified,
) = Text(text, modifier, color = color, style = MaterialTheme.typography.titleMedium)

@Composable
fun Help(
    text: String,
    modifier: Modifier = Modifier,
) = Text(text, modifier, color = Looks.colors.soft, style = Looks.letters.text)

@Composable
fun News(
    text: String,
    modifier: Modifier = Modifier,
) = Words(text, modifier.semantics { liveRegion = LiveRegionMode.Polite })

@Composable
fun Wrong(
    text: String,
    modifier: Modifier = Modifier,
) = Strong(text, modifier.semantics { liveRegion = LiveRegionMode.Assertive }, Looks.colors.bad)

@Composable
fun Countdown(
    left: Int,
    modifier: Modifier = Modifier,
) = Text(left.toString(), modifier.clearAndSetSemantics {}, style = Looks.letters.warning)
