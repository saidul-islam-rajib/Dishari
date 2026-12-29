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
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import platform.app.Device
import platform.app.Parts
import platform.app.agreements.Agreements
import platform.app.agreements.DocumentDialog
import platform.app.agreements.LOCATION
import platform.app.agreements.rememberDocument
import platform.app.answer
import platform.app.location.Access
import platform.app.location.LocationChoice
import platform.app.looks.Look
import platform.app.looks.TextSize
import platform.app.riding.RIDE_COUNTS
import platform.app.riding.SelfStartChoice
import platform.app.signals.DangerChoice
import platform.app.signals.SignalChoice
import platform.app.signals.SwitchRow
import platform.app.support.PhonePart
import platform.app.support.explain
import platform.app.texts.LocalTexts

@Composable
fun SettingsPage(
    device: Device,
    parts: Parts,
    language: String,
) {
    val texts = LocalTexts.current
    val store = device.preferences
    val languages = parts.languages
    val given by device.answers.given.collectAsState()
    val access by device.location.state.collectAsState()
    val preferences by store.current.collectAsState()
    val map by parts.holeMap.copy.collectAsState()

    Column(verticalArrangement = Arrangement.spacedBy(24.dp)) {
        parts.agreements.firstUse.firstOrNull { it.key == LOCATION }?.let { agreement ->
            LocationChoice(device.location, given.isAccepted(LOCATION)) { device.answer(agreement, it, language) }
        }
        if (given.isAccepted(LOCATION) && access == Access.Exact) {
            SelfStartChoice(device.background, device.system)
        }
        parts.agreements.firstUse.firstOrNull { it.key == RIDE_COUNTS }?.let { agreement ->
            SwitchRow(texts.write("app.ride_counts"), given.isAccepted(RIDE_COUNTS), true) {
                device.answer(agreement, it, language)
            }
        }
        SwitchRow(texts.write("app.files_on_mobile"), preferences.filesOnMobile, true) {
            store.change(preferences.copy(filesOnMobile = it))
        }
        SignalChoice(device)
        DangerChoice(device, map, language)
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
        Documents(parts.agreements, language)
        AboutPhone(device.parts.missing, parts.app.version)
    }
}

@Composable
private fun AboutPhone(
    missing: Set<PhonePart>,
    version: String,
) {
    val texts = LocalTexts.current

    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text(
            texts.write("app.phone"),
            Modifier.semantics { heading() },
            style = MaterialTheme.typography.titleMedium,
        )
        missing.map { it.explain() }.ifEmpty { listOf("app.phone_complete") }.forEach { Text(texts.write(it)) }
        Text(texts.write("app.version", mapOf("version" to version)))
    }
}

@Composable
private fun Documents(
    agreements: Agreements,
    language: String,
) {
    var open by rememberSaveable { mutableStateOf<String?>(null) }

    Column {
        Text(
            LocalTexts.current.write("app.documents"),
            Modifier.semantics { heading() },
            style = MaterialTheme.typography.titleMedium,
        )
        agreements.firstUse.forEach { agreement ->
            rememberDocument(agreements, agreement.key, language)?.let { document ->
                TextButton({ open = agreement.key }) { Text(document.title) }

                if (open == agreement.key) {
                    DocumentDialog(document) { open = null }
                }
            }
        }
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
