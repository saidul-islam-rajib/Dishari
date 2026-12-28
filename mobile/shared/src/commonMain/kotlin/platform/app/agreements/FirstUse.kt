package platform.app.agreements

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import platform.app.texts.LocalTexts

@Composable
fun FirstUse(
    agreements: Agreements,
    agreement: Agreement,
    language: String,
    onAnswer: (Boolean) -> Unit,
) {
    val texts = LocalTexts.current
    val document = rememberDocument(agreements, agreement.key, language) ?: return
    val step = agreements.firstUse.indexOf(agreement) + 1

    key(agreement.key) {
        Column(
            Modifier
                .fillMaxSize()
                .safeDrawingPadding()
                .verticalScroll(rememberScrollState())
                .padding(24.dp),
            verticalArrangement = Arrangement.spacedBy(20.dp),
        ) {
            Text(
                texts.write("app.step", mapOf("step" to step, "count" to agreements.firstUse.size)),
                style = MaterialTheme.typography.labelLarge,
            )
            Text(
                document.title,
                Modifier.semantics { heading() },
                style = MaterialTheme.typography.headlineMedium,
            )
            DocumentText(document)

            if (agreement.kind == AgreementKind.Consent) {
                Button({ onAnswer(true) }, Modifier.fillMaxWidth()) { Text(texts.write("app.yes")) }
                OutlinedButton({ onAnswer(false) }, Modifier.fillMaxWidth()) { Text(texts.write("app.not_now")) }
            } else {
                Button({ onAnswer(true) }, Modifier.fillMaxWidth()) { Text(texts.write("app.understood")) }
            }
        }
    }
}
