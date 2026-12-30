package platform.app.looks.parts

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextStyle
import platform.app.looks.Looks
import platform.app.looks.Symbol

enum class Tone {
    Plain,
    Sunk,
    Good,
    Info,
    Warn,
    Bad,
    Deep,
    Alarm,
    Danger,
}

internal val Tone.back: Color
    @Composable @ReadOnlyComposable
    get() =
        when (this) {
            Tone.Plain -> Looks.colors.card
            Tone.Sunk -> Looks.colors.sunk
            Tone.Good -> Looks.colors.mainSoft
            Tone.Info -> Looks.colors.infoSoft
            Tone.Warn -> Looks.colors.warnSoft
            Tone.Bad -> Looks.colors.badSoft
            Tone.Deep -> Looks.colors.mainDeep
            Tone.Alarm -> Looks.colors.warn
            Tone.Danger -> Looks.colors.bad
        }

internal val Tone.ink: Color
    @Composable @ReadOnlyComposable
    get() =
        when (this) {
            Tone.Plain, Tone.Sunk, Tone.Good -> Looks.colors.ink
            Tone.Info -> Looks.colors.info
            Tone.Warn -> Looks.colors.onWarnSoft
            Tone.Bad -> Looks.colors.bad
            Tone.Deep -> Looks.colors.onDeep
            Tone.Alarm -> Looks.colors.onWarn
            Tone.Danger -> Looks.colors.onBad
        }

@Composable
fun Panel(
    modifier: Modifier = Modifier,
    tone: Tone = Tone.Plain,
    content: @Composable ColumnScope.() -> Unit,
) {
    val shape = MaterialTheme.shapes.medium
    val framed =
        if (tone == Tone.Plain) modifier.border(Looks.spaces.hair, Looks.colors.line, shape) else modifier

    CompositionLocalProvider(LocalContentColor provides tone.ink) {
        Column(
            framed
                .fillMaxWidth()
                .clip(shape)
                .background(tone.back)
                .padding(Looks.spaces.normal),
            verticalArrangement = Arrangement.spacedBy(Looks.spaces.small),
            content = content,
        )
    }
}

@Composable
fun Notice(
    text: String,
    modifier: Modifier = Modifier,
    tone: Tone = Tone.Good,
    icon: String = "info",
    action: @Composable () -> Unit = {},
) = Panel(modifier, tone) {
    Row(horizontalArrangement = Arrangement.spacedBy(Looks.spaces.medium)) {
        Symbol(icon)
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
            News(text)
            action()
        }
    }
}

@Composable
fun Badge(
    text: String,
    modifier: Modifier = Modifier,
    tone: Tone = Tone.Good,
    icon: String? = null,
) = Row(
    modifier
        .clip(RoundedCornerShape(Looks.corners.round))
        .background(tone.back)
        .padding(horizontal = Looks.spaces.medium, vertical = Looks.spaces.tiny),
    horizontalArrangement = Arrangement.spacedBy(Looks.spaces.tiny),
    verticalAlignment = Alignment.CenterVertically,
) {
    icon?.let { Symbol(it, color = tone.ink, size = Looks.spaces.normal) }
    Text(text, color = tone.ink, style = MaterialTheme.typography.titleSmall)
}

data class Figure(
    val number: String,
    val unit: String,
)

@Composable
fun Figures(
    figures: List<Figure>,
    modifier: Modifier = Modifier,
) = FlowRow(
    modifier.fillMaxWidth(),
    horizontalArrangement = Arrangement.SpaceBetween,
    verticalArrangement = Arrangement.spacedBy(Looks.spaces.small),
) {
    figures.forEach { (number, unit) ->
        Column(Modifier.semantics(mergeDescendants = true) {}) {
            Text(number, style = Looks.letters.number)
            Text(unit, style = MaterialTheme.typography.titleSmall)
        }
    }
}

@Composable
fun Measure(
    figure: Figure,
    numberStyle: TextStyle,
    unitStyle: TextStyle,
    modifier: Modifier = Modifier,
) = FlowRow(
    modifier.semantics(mergeDescendants = true) {},
    horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
) {
    Text(figure.number, Modifier.alignByBaseline(), style = numberStyle)
    Text(figure.unit, Modifier.alignByBaseline(), style = unitStyle)
}

@Composable
fun Modifier.rounded(): Modifier = clip(MaterialTheme.shapes.medium)

@Composable
fun Avatar(
    name: String,
    modifier: Modifier = Modifier,
) = Box(
    modifier.size(Looks.spaces.vast).clip(CircleShape).background(Looks.colors.warn),
    contentAlignment = Alignment.Center,
) {
    Text(shorten(name), color = Looks.colors.onWarn, maxLines = 1, style = MaterialTheme.typography.titleMedium)
}

private const val FIRST_LETTERS = 2

internal fun shorten(name: String): String =
    name
        .split(Regex("\\s+"))
        .filter(String::isNotEmpty)
        .take(FIRST_LETTERS)
        .joinToString("") { it.take(1).uppercase() }

@Composable
internal fun Grip(modifier: Modifier = Modifier) =
    Box(
        modifier
            .width(Looks.spaces.vast)
            .padding(vertical = Looks.spaces.hair)
            .clip(CircleShape)
            .background(Looks.colors.line)
            .size(Looks.spaces.vast, Looks.spaces.tiny),
    )
