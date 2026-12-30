package platform.app.account

import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Entry
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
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
        ActionButton(texts.write("app.step_ask"), { isOpen = true }, kind = ButtonKind.Quiet)
        return
    }

    Entry(texts.write("app.step_question"), text, isLong = true) { text = it.take(LONGEST_QUESTION) }
    Problem(work)
    ActionButton(
        texts.write("app.step_send"),
        { work.start { steps.ask(step, text) } },
        enabled = !work.isBusy && text.isNotBlank(),
    )
}

@Composable
private fun StepCard(
    steps: OwnSteps,
    step: OwnStep,
) {
    val texts = LocalTexts.current

    Panel(tone = if (step.lifted) Tone.Good else Tone.Warn) {
        GroupTitle(texts.write(step.name))
        Words(texts.write("app.step_reason", mapOf("reason" to step.reason)))
        if (step.lifted) {
            Words(texts.write("app.step_lifted"))
        } else {
            step.hoursLeft(steps.now())?.let { Words(texts.write("app.step_ends", mapOf("hours" to it))) }
            Words(texts.write("app.step_warnings_go_on"))
        }
        step.reply?.let { Words(texts.write("app.step_reply", mapOf("reply" to it))) }
        when {
            step.lifted || step.reply != null -> {}

            step.askedAt != null -> {
                Words(texts.write("app.step_asked"))
            }

            else -> {
                AskForm(steps, step)
            }
        }
    }
}
