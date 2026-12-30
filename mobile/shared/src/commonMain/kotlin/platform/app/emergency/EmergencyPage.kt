package platform.app.emergency

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalUriHandler
import platform.app.Device
import platform.app.Parts
import platform.app.looks.Looks
import platform.app.looks.officeIcon
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.CallTile
import platform.app.looks.parts.Group
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.clock

const val EMERGENCY_ICON = "siren"

@Composable
fun EmergencyButton(
    onOpen: () -> Unit,
    modifier: Modifier = Modifier,
) = ActionButton(
    LocalTexts.current.write("app.emergency_short"),
    onOpen,
    modifier,
    ButtonKind.Bad,
    EMERGENCY_ICON,
)

@Composable
fun EmergencyPage(
    device: Device,
    parts: Parts,
    language: String,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val phone = LocalUriHandler.current
    val settings by parts.settings.values.collectAsState()
    val contacts by parts.contacts.all.collectAsState()
    val offices by parts.numbers.offices.collectAsState()
    var undialled by rememberSaveable { mutableStateOf<String?>(null) }
    val isLoud by parts.siren.isOn.collectAsState()
    val card by parts.medical.card.collectAsState()
    val number = settings.emergencyNumber()
    val call = { chosen: String -> undialled = chosen.takeUnless(phone::dial) }

    Box(Modifier.fillMaxSize().background(Looks.colors.bad).safeDrawingPadding()) {
        Page(
            title = texts.write("app.emergency"),
            back = Action(texts.write("app.back"), onClose),
            tone = Tone.Danger,
        ) {
            if (isLoud) {
                ActionButton(
                    texts.write("app.siren_stop"),
                    parts.siren::stop,
                    Modifier.fillMaxWidth(),
                    ButtonKind.Warn,
                    "bell-off",
                    isLarge = true,
                )
            }
            CallTile(
                texts.write("app.emergency_call", mapOf("number" to number)),
                texts.write("app.emergency_answers"),
                { call(number) },
            )
            undialled?.let {
                Notice(texts.write("app.emergency_no_dialler", mapOf("number" to it)), tone = Tone.Bad, icon = "phone")
            }
            Words(texts.write("app.emergency_help"))
            SpotCard(device, parts, settings)
            card?.takeIf { settings.isOn("medical.is_on") }?.let { MedicalPanel(it) }
            AlertCard(parts, settings, language, call)
            val agreed = contacts.filter { it.state == ContactState.Agreed }
            if (agreed.isNotEmpty()) {
                Panel {
                    Group(texts.write("app.contacts")) {
                        RowList(agreed) { contact ->
                            ListRow(
                                contact.name,
                                help = contact.number,
                                lead = { IconBox("phone") },
                                onClick = { call(contact.number) },
                            )
                        }
                    }
                }
            }
            if (offices.isNotEmpty()) {
                Panel {
                    Group(texts.write("app.emergency_offices")) {
                        RowList(offices) { office ->
                            ListRow(
                                office.office,
                                help = texts.about(office, office.daysSinceCheck(parts.numbers.now())),
                                lead = { IconBox(officeIcon(office.kind)) },
                                onClick = { call(office.number) },
                            )
                        }
                    }
                }
            }
            Words(texts.write("app.emergency_dialler"))
        }
    }
}

private fun Texts.about(
    office: OfficeNumber,
    days: Int,
): String =
    listOf(
        office.number,
        office.hours
            ?.let { write("app.office_hours", mapOf("from" to clock(it.opens), "to" to clock(it.closes))) }
            ?: write("app.office_always"),
        if (days == 0) write("app.office_checked_today") else write("app.office_checked", mapOf("days" to days)),
    ).joinToString("\n")
