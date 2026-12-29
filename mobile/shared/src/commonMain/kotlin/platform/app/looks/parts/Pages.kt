package platform.app.looks.parts

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.LocalContentColor
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import platform.app.looks.Looks

@Composable
fun Page(
    modifier: Modifier = Modifier,
    title: String? = null,
    help: String? = null,
    back: Action? = null,
    tone: Tone = Tone.Plain,
    foot: (@Composable ColumnScope.() -> Unit)? = null,
    content: @Composable ColumnScope.() -> Unit,
) = CompositionLocalProvider(LocalContentColor provides tone.ink) {
    BoxWithConstraints(modifier.fillMaxSize().background(if (tone == Tone.Plain) Looks.colors.page else tone.back)) {
        Column(
            Modifier
                .fillMaxWidth()
                .verticalScroll(rememberScrollState())
                .heightIn(min = maxHeight)
                .imePadding()
                .padding(Looks.spaces.wide),
            verticalArrangement = Arrangement.SpaceBetween,
        ) {
            Column(verticalArrangement = Arrangement.spacedBy(Looks.spaces.normal)) {
                if (title != null) Top(title, back)
                help?.let { Help(it) }
                content()
            }
            foot?.let {
                Column(
                    Modifier.fillMaxWidth().padding(top = Looks.spaces.large),
                    verticalArrangement = Arrangement.spacedBy(Looks.spaces.small),
                    content = it,
                )
            }
        }
    }
}

data class Action(
    val name: String,
    val run: () -> Unit,
)

@Composable
private fun Top(
    title: String,
    back: Action?,
) = Row(
    horizontalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
    verticalAlignment = Alignment.CenterVertically,
) {
    back?.let { (name, run) -> RoundButton("arrow-left", name, run) }
    PageTitle(title, Modifier.weight(1f))
}

@Composable
fun Group(
    title: String,
    modifier: Modifier = Modifier,
    help: String? = null,
    content: @Composable ColumnScope.() -> Unit,
) = Column(modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
    GroupTitle(title)
    help?.let { Help(it) }
    content()
}

@Composable
fun Sheet(
    modifier: Modifier = Modifier,
    content: @Composable ColumnScope.() -> Unit,
) = Column(
    modifier
        .fillMaxWidth()
        .clip(RoundedCornerShape(topStart = Looks.corners.large, topEnd = Looks.corners.large))
        .background(Looks.colors.card)
        .verticalScroll(rememberScrollState())
        .padding(horizontal = Looks.spaces.wide, vertical = Looks.spaces.medium),
    verticalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
) {
    Grip(Modifier.align(Alignment.CenterHorizontally))
    content()
}

@Composable
fun Question(
    title: String,
    yes: Action,
    no: Action? = null,
    onClose: () -> Unit = no?.run ?: yes.run,
    content: @Composable ColumnScope.() -> Unit,
) = AlertDialog(
    onDismissRequest = onClose,
    confirmButton = { ActionButton(yes.name, yes.run) },
    dismissButton = no?.let { { ActionButton(it.name, it.run, kind = ButtonKind.Plain) } },
    title = { GroupTitle(title) },
    text = {
        Column(
            Modifier.verticalScroll(rememberScrollState()),
            verticalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
            content = content,
        )
    },
)
