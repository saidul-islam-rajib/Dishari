package platform.app.looks.parts

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.IntrinsicSize
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextAlign
import platform.app.looks.Looks
import platform.app.looks.Symbol

private const val TILES_IN_ROW = 3
private const val LARGE_LETTERS = 1.3f

@Composable
fun <T> Chips(
    options: List<T>,
    chosen: T,
    name: (T) -> String,
    modifier: Modifier = Modifier,
    onChoose: (T) -> Unit,
) = FlowRow(
    modifier.fillMaxWidth().selectableGroup(),
    horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
    verticalArrangement = Arrangement.spacedBy(Looks.spaces.small),
) {
    options.forEach { option ->
        val isChosen = option == chosen

        Row(
            Modifier
                .clip(RoundedCornerShape(Looks.corners.round))
                .background(if (isChosen) Looks.colors.main else Looks.colors.sunk)
                .selectable(isChosen, role = Role.RadioButton) { onChoose(option) }
                .heightIn(min = Looks.touch.phone)
                .padding(horizontal = Looks.spaces.wide, vertical = Looks.spaces.small),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Strong(name(option), color = if (isChosen) Looks.colors.onMain else Looks.colors.ink)
        }
    }
}

@Composable
fun <T> Tiles(
    options: List<T>,
    chosen: T,
    name: (T) -> String,
    picture: @Composable (T) -> Unit,
    modifier: Modifier = Modifier,
    onChoose: (T) -> Unit,
) = BoxWithConstraints(modifier.fillMaxWidth().selectableGroup()) {
    val inRow = if (LocalDensity.current.fontScale > LARGE_LETTERS) TILES_IN_ROW - 1 else TILES_IN_ROW

    Column(verticalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
        options.chunked(inRow).forEach { row ->
            Row(
                Modifier.fillMaxWidth().height(IntrinsicSize.Min),
                horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
            ) {
                row.forEach { option ->
                    Tile(option == chosen, name(option), { picture(option) }, Modifier.weight(1f)) { onChoose(option) }
                }
                repeat(inRow - row.size) { Spacer(Modifier.weight(1f)) }
            }
        }
    }
}

@Composable
private fun Tile(
    isChosen: Boolean,
    name: String,
    picture: @Composable () -> Unit,
    modifier: Modifier,
    onChoose: () -> Unit,
) {
    val shape = MaterialTheme.shapes.medium

    CompositionLocalProvider(LocalContentColor provides if (isChosen) Looks.colors.main else Looks.colors.ink) {
        Column(
            modifier
                .fillMaxHeight()
                .clip(shape)
                .background(if (isChosen) Looks.colors.mainSoft else Looks.colors.card)
                .border(Looks.spaces.hair, if (isChosen) Looks.colors.main else Looks.colors.line, shape)
                .selectable(isChosen, role = Role.RadioButton, onClick = onChoose)
                .heightIn(min = Looks.touch.phone)
                .padding(Looks.spaces.small),
            verticalArrangement = Arrangement.spacedBy(Looks.spaces.tiny, Alignment.CenterVertically),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            picture()
            Text(
                name,
                color = Looks.colors.ink,
                style = MaterialTheme.typography.titleSmall,
                textAlign = TextAlign.Center,
            )
        }
    }
}

@Composable
fun OptionList(
    options: List<String>,
    chosen: Int?,
    modifier: Modifier = Modifier,
    onChoose: (Int) -> Unit,
) = Column(modifier.fillMaxWidth().selectableGroup(), verticalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
    val shape = MaterialTheme.shapes.medium

    options.forEachIndexed { index, option ->
        val isChosen = index == chosen

        Row(
            Modifier
                .fillMaxWidth()
                .clip(shape)
                .background(if (isChosen) Looks.colors.mainSoft else Looks.colors.card)
                .border(Looks.spaces.hair, if (isChosen) Looks.colors.main else Looks.colors.line, shape)
                .selectable(isChosen, role = Role.RadioButton) { onChoose(index) }
                .heightIn(min = Looks.touch.phone)
                .padding(Looks.spaces.normal),
            horizontalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Symbol(
                if (isChosen) "circle-dot" else "circle",
                color = if (isChosen) Looks.colors.main else Looks.colors.soft,
            )
            Strong(option, Modifier.weight(1f))
        }
    }
}

@Composable
fun Stepper(
    label: String,
    value: String,
    less: Action,
    more: Action,
    modifier: Modifier = Modifier,
    hasMore: Boolean = true,
) = Row(
    modifier.fillMaxWidth(),
    horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
    verticalAlignment = Alignment.CenterVertically,
) {
    Column(Modifier.weight(1f)) {
        Help(label)
        Strong(value)
    }
    RoundButton("minus", less.name, less.run)
    RoundButton("plus", more.name, more.run, enabled = hasMore)
}
