package platform.app.settings

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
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
import platform.app.looks.Looks
import platform.app.looks.Symbol
import platform.app.looks.TextSize
import platform.app.looks.parts.Chips
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.RowList
import platform.app.looks.parts.SwitchRow
import platform.app.looks.parts.Tiles
import platform.app.looks.parts.Words
import platform.app.riding.RIDE_COUNTS
import platform.app.riding.SUDDEN_MOVES
import platform.app.riding.SelfStartChoice
import platform.app.signals.DangerChoice
import platform.app.signals.SignalChoice
import platform.app.support.PhonePart
import platform.app.support.explain
import platform.app.texts.LocalTexts

private val SHARED = listOf(RIDE_COUNTS, SUDDEN_MOVES)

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

    Column(verticalArrangement = Arrangement.spacedBy(Looks.spaces.huge)) {
        parts.agreements.firstUse.firstOrNull { it.key == LOCATION }?.let { agreement ->
            LocationChoice(device.location, given.isAccepted(LOCATION)) { device.answer(agreement, it, language) }
        }
        SignalChoice(device)
        DangerChoice(device, map, language)
        if (given.isAccepted(LOCATION) && access == Access.Exact) {
            SelfStartChoice(device.background, device.system)
        }
        Group(texts.write("app.on_rides")) {
            SwitchRow(
                texts.write("app.keep_screen_on"),
                preferences.keepsScreenOn,
                help = texts.write("app.keep_screen_on_help"),
            ) {
                store.change(preferences.copy(keepsScreenOn = it))
            }
            SwitchRow(
                texts.write("app.safety_wanted"),
                preferences.checksSafety,
                help = texts.write("app.safety_wanted_help"),
            ) {
                store.change(preferences.copy(checksSafety = it))
            }
            parts.agreements.firstUse.filter { it.key in SHARED }.forEach { agreement ->
                SwitchRow(texts.write("app.shares.${agreement.key}"), given.isAccepted(agreement.key)) {
                    device.answer(agreement, it, language)
                }
            }
            SwitchRow(texts.write("app.files_on_mobile"), preferences.filesOnMobile) {
                store.change(preferences.copy(filesOnMobile = it))
            }
        }
        if (languages.size > 1) {
            Group(texts.write("app.language")) {
                Chips(
                    listOf(null) + languages.keys,
                    preferences.language,
                    { languages[it] ?: texts.write("app.like_phone") },
                ) { store.change(preferences.copy(language = it)) }
            }
        }
        Group(texts.write("app.look")) {
            Tiles(
                Look.entries,
                preferences.look,
                { texts.write("app.look_${it.name.lowercase()}") },
                { Symbol(it.icon) },
            ) { store.change(preferences.copy(look = it)) }
        }
        Group(texts.write("app.text_size")) {
            Chips(TextSize.entries, preferences.textSize, { texts.write("app.text_${it.name.lowercase()}") }) {
                store.change(preferences.copy(textSize = it))
            }
        }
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

    Group(texts.write("app.phone")) {
        missing.map { it.explain() }.ifEmpty { listOf("app.phone_complete") }.forEach { Words(texts.write(it)) }
        Help(texts.write("app.version", mapOf("version" to version)))
    }
}

@Composable
private fun Documents(
    agreements: Agreements,
    language: String,
) {
    var open by rememberSaveable { mutableStateOf<String?>(null) }

    Group(LocalTexts.current.write("app.documents")) {
        RowList(agreements.firstUse) { agreement ->
            rememberDocument(agreements, agreement.key, language)?.let { document ->
                ListRow(document.title, lead = { IconBox("file-text") }, onClick = { open = agreement.key })

                if (open == agreement.key) {
                    DocumentDialog(document) { open = null }
                }
            }
        }
    }
}
