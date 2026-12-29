package platform.app.collecting

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import platform.app.Parts
import platform.app.agreements.Agreement
import platform.app.agreements.Agreements
import platform.app.agreements.DocumentText
import platform.app.agreements.rememberDocument
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import kotlin.time.Duration.Companion.seconds

private val PROBLEMS = FilmState.entries.toSet() - setOf(FilmState.Off, FilmState.Starting, FilmState.Filming)

@Composable
fun CollectCard(
    parts: Parts,
    settings: SettingValues,
    language: String,
) {
    val texts = LocalTexts.current
    val collecting = parts.collecting
    var state by remember { mutableStateOf(collecting.findState()) }
    val scope = rememberCoroutineScope()
    var isReading by remember { mutableStateOf(false) }

    LaunchedEffect(collecting, settings) {
        while (true) {
            state = collecting.findState()
            delay(settings.number("ride.check_seconds").seconds)
        }
    }

    if (state == CollectState.Hidden) return

    val film by collecting.film.collectAsState()

    fun begin() {
        scope.launch {
            collecting.start()
            state = collecting.findState()
            isReading = state == CollectState.RulesNeeded
        }
    }

    Column(
        Modifier.fillMaxWidth().padding(horizontal = 24.dp, vertical = 8.dp),
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        Text(
            texts.write("app.collect_${state.name.lowercase()}"),
            Modifier.semantics { liveRegion = LiveRegionMode.Polite },
            style = MaterialTheme.typography.titleMedium,
        )

        if (film in PROBLEMS) {
            Text(
                texts.write("app.film_${film.name.lowercase()}"),
                Modifier.semantics { liveRegion = LiveRegionMode.Assertive },
                color = MaterialTheme.colorScheme.error,
            )
        }

        if (state != CollectState.Recording) WaitingRides(parts.rideBox)

        when (state) {
            CollectState.Recording -> {
                OutlinedButton({
                    collecting.stop()
                    state = collecting.findState()
                }) { Text(texts.write("app.collect_stop")) }
            }

            CollectState.TooDark, CollectState.NoLocation -> {
                return@Column
            }

            else -> {
                Button(::begin) { Text(texts.write("app.collect_start")) }
            }
        }
    }

    collecting.findNextRule()?.takeIf { isReading }?.let { rule ->
        Rules(parts.agreements, rule, language, onNo = { isReading = false }) {
            collecting.accept(rule, language)
            begin()
        }
    }
}

@Composable
private fun WaitingRides(box: RideBox) {
    val texts = LocalTexts.current
    val waiting by box.waiting.collectAsState()
    val problems by box.problems.collectAsState()
    val state by box.state.collectAsState()

    if (waiting.isNotEmpty()) {
        Text(state.hold?.explain(texts) ?: texts.write("app.rides_waiting", mapOf("count" to waiting.size)))
    }
    problems.forEach { Text(it.explain(texts), color = MaterialTheme.colorScheme.error) }
}

@Composable
private fun Rules(
    agreements: Agreements,
    rule: Agreement,
    language: String,
    onNo: () -> Unit,
    onYes: () -> Unit,
) {
    val texts = LocalTexts.current
    val document = rememberDocument(agreements, rule.key, language) ?: return

    AlertDialog(
        onDismissRequest = onNo,
        confirmButton = { Button(onYes) { Text(texts.write("app.yes")) } },
        dismissButton = { TextButton(onNo) { Text(texts.write("app.not_now")) } },
        title = { Text(document.title) },
        text = { Column(Modifier.verticalScroll(rememberScrollState())) { DocumentText(document) } },
    )
}
