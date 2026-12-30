package platform.app.emergency

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import platform.app.Device
import platform.app.Parts
import platform.app.connection.PhoneSystem
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Chips
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.PageTitle
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import platform.app.texts.Texts

private fun Texts.blood(group: BloodGroup) = write("app.blood.${group.name}")

@Composable
fun MedicalPanel(
    card: MedicalCard,
    modifier: Modifier = Modifier,
) {
    val texts = LocalTexts.current

    Panel(modifier, Tone.Bad) {
        Words(texts.write("app.medical_for_helpers"))
        if (card.name.isNotBlank()) PageTitle(card.name)
        if (card.blood != BloodGroup.Unknown) Fact(texts.write("app.medical_blood"), texts.blood(card.blood))
        if (card.allergies.isNotBlank()) Fact(texts.write("app.medical_allergies"), card.allergies)
        if (card.medicines.isNotBlank()) Fact(texts.write("app.medical_medicines"), card.medicines)
    }
}

@Composable
private fun Fact(
    label: String,
    value: String,
) = Column {
    Words(label)
    Strong(value)
}

@Composable
fun MedicalPage(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val kept by parts.medical.card.collectAsState()
    val session by parts.session.state.collectAsState()
    val start = kept ?: MedicalCard(name = session.account?.name.orEmpty())
    val most = settings.wholeNumber("medical.most_letters")
    var name by rememberSaveable { mutableStateOf(start.name) }
    var blood by rememberSaveable { mutableStateOf(start.blood) }
    var allergies by rememberSaveable { mutableStateOf(start.allergies) }
    var medicines by rememberSaveable { mutableStateOf(start.medicines) }
    var isSaved by rememberSaveable { mutableStateOf(false) }
    val card = MedicalCard(name, blood, allergies, medicines).tidy()
    val hasChanged = card != (kept ?: MedicalCard()).copy(owner = null)

    Page(
        title = texts.write("app.medical"),
        help = texts.write("app.medical_help"),
        back = Action(texts.write("app.back"), onClose),
        foot = {
            if (isSaved && !hasChanged) Notice(texts.write("app.medical_saved"), icon = "check")
            ActionButton(
                texts.write("app.medical_save"),
                {
                    parts.medical.keep(card)
                    isSaved = true
                },
                Modifier.fillMaxWidth(),
                enabled = !card.isEmpty && hasChanged,
                icon = "check",
            )
        },
    ) {
        if (!card.isEmpty) MedicalPanel(card)
        Group(texts.write("app.medical_blood")) {
            Chips(BloodGroup.entries, blood, texts::blood) { blood = it }
        }
        Entry(texts.write("app.medical_name"), name) { name = it.take(most) }
        Entry(
            texts.write("app.medical_allergies"),
            allergies,
            help = texts.write("app.medical_allergies_help"),
            isLong = true,
        ) { allergies = it.take(most) }
        Entry(
            texts.write("app.medical_medicines"),
            medicines,
            help = texts.write("app.medical_medicines_help"),
            isLong = true,
        ) { medicines = it.take(most) }
        Notice(texts.write("app.medical_private"), icon = "smartphone")
        Help(texts.write("app.medical_lock_${device.system.name.lowercase()}"))
        if (kept != null) {
            ActionButton(
                texts.write("app.medical_delete"),
                {
                    parts.medical.delete()
                    name = ""
                    blood = BloodGroup.Unknown
                    allergies = ""
                    medicines = ""
                    isSaved = false
                },
                Modifier.fillMaxWidth(),
                ButtonKind.Quiet,
                "trash-2",
            )
        }
    }
}
