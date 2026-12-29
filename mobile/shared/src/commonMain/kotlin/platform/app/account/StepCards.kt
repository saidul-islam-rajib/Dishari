package platform.app.account

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts

private const val LONGEST_QUESTION = 1000

@Composable
fun StepCards(steps: OwnSteps) {
    val all by steps.all.collectAsState()
    val reading = rememberWork()

    LaunchedEffect(Unit) { reading.run { steps.read() } }
    all.forEach { StepCard(steps, it) }
}

@Composable
private fun AskForm(
    steps: OwnSteps,
    step: OwnStep,
) {
    val texts = LocalTexts.current
    val work = rememberWork(step)
    var isOpen by rememberSaveable { mutableStateOf(false) }
    var text by rememberSaveable { mutableStateOf("") }

    if (!isOpen) {
        OutlinedButton({ isOpen = true }) { Text(texts.write("app.step_ask")) }
        return
    }

    OutlinedTextField(
        text,
        { text = it.take(LONGEST_QUESTION) },
        Modifier.fillMaxWidth(),
        label = { Text(texts.write("app.step_question")) },
    )
    Problem(work)
    Button({ work.start { steps.ask(step, text) } }, enabled = !work.isBusy && text.isNotBlank()) {
        Text(texts.write("app.step_send"))
    }
}

@Composable
private fun StepCard(
    steps: OwnSteps,
    step: OwnStep,
) {
    val texts = LocalTexts.current

    Card(Modifier.fillMaxWidth()) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(
                texts.write(step.name),
                Modifier.semantics { heading() },
                style = MaterialTheme.typography.titleMedium,
            )
            Text(texts.write("app.step_reason", mapOf("reason" to step.reason)))
            if (step.lifted) {
                Text(texts.write("app.step_lifted"))
            } else {
                step.hoursLeft(steps.now())?.let { Text(texts.write("app.step_ends", mapOf("hours" to it))) }
                Text(texts.write("app.step_warnings_go_on"))
            }
            step.reply?.let { Text(texts.write("app.step_reply", mapOf("reply" to it))) }
            when {
                step.lifted || step.reply != null -> {}

                step.askedAt != null -> {
                    Text(texts.write("app.step_asked"))
                }

                else -> {
                    AskForm(steps, step)
                }
            }
        }
    }
}
