package platform.app.settings

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import platform.app.looks.Look
import platform.app.looks.TextSize
import platform.app.texts.LocalTexts

@Composable
fun SettingsPage(
    store: PreferenceStore,
    languages: Map<String, String>,
) {
    val texts = LocalTexts.current
    val preferences by store.current.collectAsState()

    Column(verticalArrangement = Arrangement.spacedBy(24.dp)) {
        if (languages.size > 1) {
            Choice(
                title = texts.write("app.language"),
                options = listOf(null) + languages.keys,
                chosen = preferences.language,
                name = { languages[it] ?: texts.write("app.like_phone") },
                onChoose = { store.change(preferences.copy(language = it)) },
            )
        }
        Choice(
            title = texts.write("app.look"),
            options = Look.entries,
            chosen = preferences.look,
            name = { texts.write("app.look_${it.name.lowercase()}") },
            onChoose = { store.change(preferences.copy(look = it)) },
        )
        Choice(
            title = texts.write("app.text_size"),
            options = TextSize.entries,
            chosen = preferences.textSize,
            name = { texts.write("app.text_${it.name.lowercase()}") },
            onChoose = { store.change(preferences.copy(textSize = it)) },
        )
    }
}

@Composable
private fun <T> Choice(
    title: String,
    options: List<T>,
    chosen: T,
    name: (T) -> String,
    onChoose: (T) -> Unit,
) {
    Column(Modifier.selectableGroup()) {
        Text(title, Modifier.semantics { heading() }, style = MaterialTheme.typography.titleMedium)
        options.forEach { option ->
            Row(
                Modifier
                    .fillMaxWidth()
                    .heightIn(min = 48.dp)
                    .selectable(option == chosen, role = Role.RadioButton) { onChoose(option) },
                horizontalArrangement = Arrangement.spacedBy(12.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                RadioButton(selected = option == chosen, onClick = null)
                Text(name(option))
            }
        }
    }
}
