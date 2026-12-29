package platform.app.collecting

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
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import platform.app.Parts
import platform.app.agreements.Agreement
import platform.app.agreements.Agreements
import platform.app.agreements.DocumentText
import platform.app.agreements.rememberDocument
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.News
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Question
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Wrong
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import kotlin.time.Duration.Companion.seconds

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

    Panel(tone = Tone.Sunk) {
        GroupTitle(
            texts.write("app.collect_${state.name.lowercase()}"),
            Modifier.semantics { liveRegion = LiveRegionMode.Polite },
        )

        if (film.isProblem) Wrong(texts.write(film.text))

        if (state != CollectState.Recording) WaitingRides(parts.rideBox)

        when (state) {
            CollectState.Recording -> {
                ActionButton(texts.write("app.collect_stop"), {
                    collecting.stop()
                    state = collecting.findState()
                }, kind = ButtonKind.Warn)
            }

            CollectState.TooDark, CollectState.NoLocation -> {
                return@Panel
            }

            else -> {
                ActionButton(texts.write("app.collect_start"), ::begin, icon = "video")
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
        News(state.hold?.explain(texts) ?: texts.write("app.rides_waiting", mapOf("count" to waiting.size)))
    }
    problems.forEach { Wrong(it.explain(texts)) }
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

    Question(
        document.title,
        yes = Action(texts.write("app.yes"), onYes),
        no = Action(texts.write("app.not_now"), onNo),
    ) { DocumentText(document) }
}
