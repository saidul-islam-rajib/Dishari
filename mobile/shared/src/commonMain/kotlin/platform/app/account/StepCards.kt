package platform.app.account

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts

@Composable
fun StepCards(steps: OwnSteps) {
    val all by steps.all.collectAsState()
    val reading = rememberWork()

    LaunchedEffect(Unit) { reading.run { steps.read() } }
    all.forEach { StepCard(steps, it) }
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
            step.hoursLeft(steps.now())?.let { Text(texts.write("app.step_ends", mapOf("hours" to it))) }
            Text(texts.write("app.step_warnings_go_on"))
        }
    }
}
