package platform.app.account

import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import platform.app.Device
import platform.app.Parts
import platform.app.agreements.LOCATION
import platform.app.emergency.ContactState
import platform.app.emergency.EmergencyContact
import platform.app.emergency.MEDICAL_ICON
import platform.app.emergency.MedicalCard
import platform.app.location.Access
import platform.app.looks.parts.Badge
import platform.app.looks.parts.Group
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Panel
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Tone
import platform.app.settings.Preferences
import platform.app.settings.SettingValues
import platform.app.signals.SignalWay
import platform.app.texts.LocalTexts

enum class SafetyStep(
    val icon: String,
) {
    Contact("phone"),
    Sound("volume-2"),
    Location("map-pin"),
    Medical(MEDICAL_ICON),
}

data class SafetyFacts(
    val contacts: List<EmergencyContact>,
    val preferences: Preferences,
    val isLocationAllowed: Boolean,
    val access: Access,
    val card: MedicalCard?,
)

fun SafetyFacts.checkSteps(settings: SettingValues): Map<SafetyStep, Boolean> =
    SafetyStep.entries
        .filter { it != SafetyStep.Medical || settings.isOn("medical.is_on") }
        .associateWith {
            when (it) {
                SafetyStep.Contact -> contacts.any { contact -> contact.state == ContactState.Agreed }
                SafetyStep.Sound -> SignalWay.Voice in preferences.signals
                SafetyStep.Location -> isLocationAllowed && access == Access.Exact
                SafetyStep.Medical -> card != null
            }
        }

@Composable
fun SafetyCheckup(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    onOpen: (SafetyStep) -> Unit,
) {
    val texts = LocalTexts.current
    val contacts by parts.contacts.all.collectAsState()
    val preferences by device.preferences.current.collectAsState()
    val given by device.answers.given.collectAsState()
    val access by device.location.state.collectAsState()
    val card by parts.medical.card.collectAsState()

    if (!settings.isOn("checkup.is_on")) return
    val steps = SafetyFacts(contacts, preferences, given.isAccepted(LOCATION), access, card).checkSteps(settings)
    val counts = mapOf("done" to steps.values.count { it }, "all" to steps.size)

    Panel {
        Group(texts.write("app.checkup"), help = texts.write("app.checkup_done", counts)) {
            RowList(steps.keys.toList()) { step ->
                val isDone = steps.getValue(step)
                val name = "app.checkup_${step.name.lowercase()}"

                ListRow(
                    texts.write(name),
                    help = if (isDone) null else texts.write("${name}_help"),
                    lead = { IconBox(step.icon) },
                    onClick = { onOpen(step) },
                ) {
                    Badge(
                        texts.write(if (isDone) "app.checkup_ready" else "app.checkup_open"),
                        tone = if (isDone) Tone.Good else Tone.Warn,
                    )
                }
            }
        }
    }
}
