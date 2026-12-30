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
import platform.app.looks.parts.Page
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

    if (isMedical) {
        MedicalPage(device, parts, settings) { isMedical = false }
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
    }
}
