package platform.app.looks.parts

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Switch
import androidx.compose.material3.SwitchDefaults
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.semantics.Role
import platform.app.looks.Looks
import platform.app.looks.Symbol

@Composable
fun IconBox(
    icon: String,
    modifier: Modifier = Modifier,
    tone: Tone = Tone.Sunk,
) = Box(
    modifier.size(Looks.spaces.vast).clip(MaterialTheme.shapes.medium).background(tone.back),
    contentAlignment = Alignment.Center,
) { Symbol(icon, color = tone.ink) }

@Composable
fun ListRow(
    title: String,
    modifier: Modifier = Modifier,
    help: String? = null,
    lead: (@Composable () -> Unit)? = null,
    onClick: (() -> Unit)? = null,
    end: (@Composable () -> Unit)? = null,
) = Row(
    modifier
        .fillMaxWidth()
        .then(if (onClick == null) Modifier else Modifier.clickable(role = Role.Button, onClick = onClick))
        .heightIn(min = Looks.touch.phone)
        .padding(vertical = Looks.spaces.small),
    horizontalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
    verticalAlignment = Alignment.CenterVertically,
) {
    lead?.invoke()
    Column(Modifier.weight(1f)) {
        Strong(title)
        help?.let { Help(it) }
    }
    if (end != null) {
        end()
    } else if (onClick != null) {
        Symbol("chevron-right", color = Looks.colors.soft, size = Looks.spaces.wide)
    }
}

@Composable
fun SwitchRow(
    name: String,
    isOn: Boolean,
    canChange: Boolean = true,
    help: String? = null,
    onChange: (Boolean) -> Unit,
) = ListRow(
    name,
    Modifier.toggleable(isOn, canChange, Role.Switch, onValueChange = onChange),
    help,
) {
    Switch(
        isOn,
        onCheckedChange = null,
        enabled = canChange,
        colors =
            SwitchDefaults.colors(
                disabledCheckedTrackColor = Looks.colors.onMainSoft,
                disabledCheckedThumbColor = Looks.colors.mainDeep,
            ),
    )
}

@Composable
fun <T> RowList(
    items: List<T>,
    modifier: Modifier = Modifier,
    row: @Composable (T) -> Unit,
) = Column(modifier) {
    items.forEachIndexed { index, item ->
        if (index > 0) HorizontalDivider(color = Looks.colors.line)
        row(item)
    }
}
