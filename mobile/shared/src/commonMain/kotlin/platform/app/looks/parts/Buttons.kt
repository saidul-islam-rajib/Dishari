package platform.app.looks.parts

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.defaultMinSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonColors
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import platform.app.looks.Looks
import platform.app.looks.Symbol

enum class ButtonKind {
    Main,
    Warn,
    Soft,
    Quiet,
    Plain,
    Bad,
    BadEdge,
    Deep,
}

private val ButtonKind.back: Color
    @Composable @ReadOnlyComposable
    get() =
        when (this) {
            ButtonKind.Main -> Looks.colors.main
            ButtonKind.Warn -> Looks.colors.warn
            ButtonKind.Soft -> Looks.colors.mainSoft
            ButtonKind.Quiet -> Looks.colors.card
            ButtonKind.Plain -> Color.Transparent
            ButtonKind.Bad, ButtonKind.BadEdge -> Looks.colors.bad
            ButtonKind.Deep -> Looks.colors.mainDeep
        }

private val ButtonKind.ink: Color
    @Composable @ReadOnlyComposable
    get() =
        when (this) {
            ButtonKind.Main -> Looks.colors.onMain
            ButtonKind.Warn -> Looks.colors.onWarn
            ButtonKind.Soft, ButtonKind.Quiet -> Looks.colors.ink
            ButtonKind.Plain -> Looks.colors.main
            ButtonKind.Bad, ButtonKind.BadEdge -> Looks.colors.onBad
            ButtonKind.Deep -> Looks.colors.onDeep
        }

private val ButtonKind.edge: BorderStroke?
    @Composable @ReadOnlyComposable
    get() =
        when (this) {
            ButtonKind.Quiet -> BorderStroke(Looks.spaces.hair, Looks.colors.line)
            ButtonKind.Deep -> BorderStroke(Looks.spaces.hair, Looks.colors.onMainSoft)
            ButtonKind.BadEdge -> BorderStroke(Looks.spaces.hair, Looks.colors.onBad)
            else -> null
        }

@Composable
private fun ButtonKind.toColors(): ButtonColors =
    if (this == ButtonKind.Plain) {
        ButtonDefaults.textButtonColors(contentColor = ink)
    } else {
        ButtonDefaults.buttonColors(containerColor = back, contentColor = ink)
    }

@Composable
fun ActionButton(
    label: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    kind: ButtonKind = ButtonKind.Main,
    icon: String? = null,
    enabled: Boolean = true,
    isLarge: Boolean = false,
) = Button(
    onClick,
    modifier.defaultMinSize(minHeight = if (isLarge) Looks.touch.large else Looks.touch.phone),
    enabled = enabled,
    shape = MaterialTheme.shapes.medium,
    colors = kind.toColors(),
    border = kind.edge,
    contentPadding = PaddingValues(horizontal = Looks.spaces.wide, vertical = Looks.spaces.medium),
) {
    Row(
        horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        icon?.let { Symbol(it, size = Looks.spaces.wide) }
        Text(
            label,
            style = if (isLarge) Looks.letters.heading else MaterialTheme.typography.titleMedium,
            textAlign = TextAlign.Center,
        )
    }
}

@Composable
fun CallTile(
    label: String,
    help: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
) = Button(
    onClick,
    modifier.fillMaxWidth(),
    shape = MaterialTheme.shapes.large,
    colors = ButtonDefaults.buttonColors(containerColor = Looks.colors.card, contentColor = Looks.colors.bad),
    contentPadding = PaddingValues(Looks.spaces.wide),
) {
    Column(
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(Looks.spaces.small),
    ) {
        Symbol("phone", size = Looks.touch.phone)
        Text(label, style = Looks.letters.number, textAlign = TextAlign.Center)
        Text(help, style = Looks.letters.large, textAlign = TextAlign.Center)
    }
}

@Composable
fun RoundButton(
    icon: String,
    name: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    kind: ButtonKind = ButtonKind.Quiet,
    enabled: Boolean = true,
) = Button(
    onClick,
    modifier.size(Looks.touch.phone).semantics { contentDescription = name },
    enabled = enabled,
    shape = CircleShape,
    colors = kind.toColors(),
    border = kind.edge,
    contentPadding = PaddingValues(Looks.spaces.hair),
) { Symbol(icon) }
