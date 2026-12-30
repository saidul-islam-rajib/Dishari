package platform.app.account

import androidx.compose.foundation.relocation.BringIntoViewRequester
import androidx.compose.foundation.relocation.bringIntoViewRequester
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import kotlinx.coroutines.launch
import platform.app.Device
import platform.app.Parts
import platform.app.emergency.MedicalPage
import platform.app.joining.JoiningPages
import platform.app.joining.JoiningPart
import platform.app.joining.JoiningRows
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Page
import platform.app.money.MoneyPages
import platform.app.money.MoneyPart
import platform.app.money.MoneyRows
import platform.app.privacy.PRIVACY_ICON
import platform.app.privacy.PrivacyPage
import platform.app.texts.LocalTexts

@Composable
fun AccountTab(
    device: Device,
    parts: Parts,
    title: String,
    language: String,
    onSettings: () -> Unit,
) {
    val texts = LocalTexts.current
    val settings by parts.settings.values.collectAsState()
    val session by parts.session.state.collectAsState()
    val scope = rememberCoroutineScope()
    val account = remember { BringIntoViewRequester() }
    var isMedical by rememberSaveable { mutableStateOf(false) }
    var joining by rememberSaveable { mutableStateOf<JoiningPart?>(null) }
    var money by rememberSaveable { mutableStateOf<MoneyPart?>(null) }
    var isPrivacy by rememberSaveable { mutableStateOf(false) }

    if (isMedical) {
        MedicalPage(device, parts, settings) { isMedical = false }
        return
    }

    joining?.let {
        JoiningPages(device, parts, settings, language, it) { joining = null }
        return
    }

    money?.let {
        MoneyPages(device, parts, it) { money = null }
        return
    }

    if (isPrivacy) {
        PrivacyPage(device, parts, settings, language) { isPrivacy = false }
        return
    }

    Page(title = texts.write(title), help = texts.write("${title}_help")) {
        val checkup = @Composable {
            SafetyCheckup(device, parts, settings) {
                when (it) {
                    SafetyStep.Contact -> scope.launch { account.bringIntoView() }
                    SafetyStep.Sound, SafetyStep.Location -> onSettings()
                    SafetyStep.Medical -> isMedical = true
                }
            }
        }

        if (session.isSignedIn) checkup()
        AccountPage(parts, language, Modifier.bringIntoViewRequester(account))
        if (!session.isSignedIn) checkup()
        if (session.isSignedIn) {
            JoiningRows(parts.joining) { joining = it }
            MoneyRows(parts.joining) { money = it }
        }
        ListRow(
            texts.write("app.privacy"),
            help = texts.write("app.privacy_row_help"),
            lead = { IconBox(PRIVACY_ICON) },
            onClick = { isPrivacy = true },
        )
    }
}
