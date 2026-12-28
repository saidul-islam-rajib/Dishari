package platform.app.agreements

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import platform.app.texts.LocalTexts

private const val POINT = "•"

@Composable
fun rememberDocument(
    agreements: Agreements,
    key: String,
    language: String,
): Document? {
    val found by produceState<Pair<String, Document>?>(null, key, language) {
        value = key to agreements.read(key, language)
    }
    return found?.takeIf { it.first == key }?.second
}

@Composable
fun DocumentText(document: Document) {
    Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
        document.parts.forEach { part ->
            if (part.isPoint) {
                Row(
                    Modifier.semantics(mergeDescendants = true) {},
                    horizontalArrangement = Arrangement.spacedBy(8.dp),
                ) {
                    Text(POINT)
                    Text(part.text)
                }
            } else {
                Text(part.text)
            }
        }
    }
}

@Composable
fun DocumentDialog(
    document: Document,
    onClose: () -> Unit,
) = AlertDialog(
    onDismissRequest = onClose,
    confirmButton = { TextButton(onClose) { Text(LocalTexts.current.write("app.close")) } },
    title = { Text(document.title) },
    text = { Column(Modifier.verticalScroll(rememberScrollState())) { DocumentText(document) } },
)
