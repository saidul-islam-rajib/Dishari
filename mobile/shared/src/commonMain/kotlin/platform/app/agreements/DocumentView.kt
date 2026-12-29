package platform.app.agreements

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.semantics
import platform.app.looks.Looks
import platform.app.looks.Symbol
import platform.app.looks.parts.Action
import platform.app.looks.parts.Question
import platform.app.looks.parts.Words
import platform.app.texts.LocalTexts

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
    Column(verticalArrangement = Arrangement.spacedBy(Looks.spaces.medium)) {
        document.parts.forEach { part ->
            if (part.isPoint) {
                Row(
                    Modifier.semantics(mergeDescendants = true) {},
                    horizontalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
                ) {
                    Symbol("check")
                    Words(part.text)
                }
            } else {
                Words(part.text)
            }
        }
    }
}

@Composable
fun DocumentDialog(
    document: Document,
    onClose: () -> Unit,
) = Question(document.title, Action(LocalTexts.current.write("app.close"), onClose)) { DocumentText(document) }
