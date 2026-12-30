package platform.app.agreements

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import platform.app.looks.DangerSign
import platform.app.emergency.EmergencyButton
import platform.app.looks.Looks
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Headline
import platform.app.looks.parts.Page
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Tone
import platform.app.looks.parts.back
import platform.app.texts.LocalTexts

private const val WELCOME_SIGN = "pothole"

@Composable
fun FirstUse(
    agreements: Agreements,
    agreement: Agreement,
    language: String,
    onEmergency: () -> Unit,
    onAnswer: (Boolean) -> Unit,
) {
    val texts = LocalTexts.current
    val document = rememberDocument(agreements, agreement.key, language) ?: return
    val step = agreements.firstUse.indexOf(agreement) + 1

    val isConsent = agreement.kind == AgreementKind.Consent
    val tone = if (isConsent) Tone.Plain else Tone.Deep

    key(agreement.key) {
        Box(Modifier.fillMaxSize().background(if (isConsent) Looks.colors.page else tone.back).safeDrawingPadding()) {
            Page(tone = tone, foot = { Answers(isConsent, onAnswer) }) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Strong(
                        texts.write("app.step", mapOf("step" to step, "count" to agreements.firstUse.size)),
                        Modifier.weight(1f),
                    )
                    EmergencyButton(onEmergency)
                }
                if (!isConsent) {
                    DangerSign(WELCOME_SIGN, document.title, Modifier.clearAndSetSemantics {}, Looks.spaces.vast * 2)
                }
                Headline(document.title)
                DocumentText(document)
            }
        }
    }
}

@Composable
private fun Answers(
    isConsent: Boolean,
    onAnswer: (Boolean) -> Unit,
) {
    val texts = LocalTexts.current

    if (isConsent) {
        ActionButton(texts.write("app.yes"), { onAnswer(true) }, Modifier.fillMaxWidth())
        ActionButton(texts.write("app.not_now"), { onAnswer(false) }, Modifier.fillMaxWidth(), ButtonKind.Quiet)
    } else {
        ActionButton(texts.write("app.understood"), { onAnswer(true) }, Modifier.fillMaxWidth(), ButtonKind.Warn)
    }
}
