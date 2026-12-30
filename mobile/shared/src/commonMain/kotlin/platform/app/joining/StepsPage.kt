package platform.app.joining

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import platform.app.account.Problem
import platform.app.looks.paperIcon
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.ProgressLine
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.looks.vehicleIcon
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.day

private class Step(
    val key: String,
    val title: String,
    val icon: String,
    val help: String,
    val isDone: Boolean,
    val isWrong: Boolean = false,
)

@Composable
internal fun StepsPage(
    joining: Joining,
    rider: OwnRider,
    onClose: () -> Unit,
    onOpen: (String) -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    val steps = listSteps(joining, rider, texts)

    Page(
        title = texts.write("app.rider"),
        back = Action(texts.write("app.back"), onClose),
        foot =
            if (rider.canSend) {
                {
                    Problem(work)
                    ActionButton(
                        texts.write("app.rider_send"),
                        { work.start { joining.book.send() } },
                        Modifier.fillMaxWidth(),
                        enabled = rider.isReady(joining.today) && !work.isBusy,
                    )
                    Help(texts.write("app.rider_private"))
                }
            } else {
                null
            },
    ) {
        StateNews(joining, rider)
        if (rider.state == RiderState.Approved) {
            WorkPhotoNews(joining) { onOpen(WORK_PHOTO.key) }
        } else {
            Progress(rider, joining)
        }
        RowList(steps) { step ->
            ListRow(
                step.title,
                help = step.help,
                lead = { StepSign(step) },
                onClick = { onOpen(step.key) },
            )
        }
        if (rider.vehicle == null) Help(texts.write("app.rider_papers_later"))
    }
}

@Composable
private fun StepSign(step: Step) =
    IconBox(
        if (step.isDone) "check" else step.icon,
        tone =
            when {
                step.isWrong -> Tone.Bad
                step.isDone -> Tone.Good
                else -> Tone.Sunk
            },
    )

@Composable
private fun Progress(
    rider: OwnRider,
    joining: Joining,
) {
    val done = rider.countDone(joining.today)
    val all = rider.countSteps()

    GroupTitle(LocalTexts.current.write("app.rider_steps_done", mapOf("done" to done, "all" to all)))
    ProgressLine(done, all)
}

@Composable
private fun StateNews(
    joining: Joining,
    rider: OwnRider,
) {
    val texts = LocalTexts.current
    val reason = mapOf("reason" to rider.reason.orEmpty())

    when (rider.state) {
        RiderState.Open -> {
            Help(texts.write("app.rider_open_help"))
        }

        RiderState.Waiting -> {
            Panel(tone = Tone.Info) {
                GroupTitle(texts.write("app.rider_checking"))
                Words(texts.write("app.rider_checking_help"))
            }
        }

        RiderState.Refused -> {
            Notice(texts.write("app.rider_refused", reason), tone = Tone.Bad, icon = "triangle-alert")
        }

        RiderState.Stopped -> {
            Notice(texts.write("app.rider_stopped", reason), tone = Tone.Bad, icon = "triangle-alert")
        }

        RiderState.Approved -> {
            Approved(joining, rider)
        }
    }
}

@Composable
private fun Approved(
    joining: Joining,
    rider: OwnRider,
) {
    val texts = LocalTexts.current

    if (rider.isReady(joining.today)) {
        Panel(tone = Tone.Good) {
            GroupTitle(texts.write("app.rider_approved"))
            Words(
                rider.goodUntil?.let { texts.write("app.rider_good_until", mapOf("day" to texts.day(it))) }
                    ?: texts.write("app.rider_approved_help"),
            )
        }
    } else {
        Notice(texts.write("app.rider_paper_missing"), tone = Tone.Warn, icon = "triangle-alert")
    }
    rider.findEnding(joining.today, joining.settings.wholeNumber(REMIND_DAYS)).forEach {
        Notice(
            texts.write(
                "app.paper_ends_soon",
                mapOf(
                    "paper" to joining.info.paper(it.paper).nameIn(joining.language),
                    "day" to it.lastDay?.let(texts::day).orEmpty(),
                ),
            ),
            tone = Tone.Warn,
            icon = "clock",
        )
    }
}

internal const val REMIND_DAYS = "papers.remind_days"

@Composable
private fun listSteps(
    joining: Joining,
    rider: OwnRider,
    texts: Texts,
): List<Step> {
    val vehicle = rider.vehicle

    return listOf(
        Step(DETAILS, texts.write("app.rider_details"), "user", "${rider.name}, ${rider.city}", true),
        Step(
            VEHICLE,
            texts.write("app.rider_vehicle"),
            vehicleIcon(vehicle?.kind.orEmpty()),
            vehicle?.let { "${it.plate}, ${it.brand} ${it.model}" } ?: texts.write("app.paper_step_missing"),
            vehicle != null,
        ),
    ) +
        rider.steps.map { step ->
            val kind = joining.info.paper(step.paper)

            Step(
                step.paper,
                kind.nameIn(joining.language),
                paperIcon(step.paper),
                describe(step, joining, rider, texts),
                step.isGiven,
                step.state == StepState.Refused || step.state == StepState.Ended,
            )
        } +
        Step(
            LESSON_STEP,
            texts.write("app.lesson"),
            "graduation-cap",
            texts.write(if (rider.hasPassedLesson) "app.lesson_passed" else "app.lesson_missing"),
            rider.hasPassedLesson,
        )
}

private fun describe(
    step: PaperStep,
    joining: Joining,
    rider: OwnRider,
    texts: Texts,
): String {
    val kind = joining.info.paper(step.paper)
    val refusal = rider.refusalOf(kind)
    val neededFrom = step.neededFrom

    return when {
        step.hasNewer -> {
            texts.write("app.paper_step_newer")
        }

        step.state == StepState.Refused && refusal != null -> {
            joining.info.explain(refusal, joining.language)
        }

        step.state == StepState.Missing && neededFrom != null && step.isLater(joining.today) -> {
            texts.write("app.paper_step_from", mapOf("day" to texts.day(neededFrom)))
        }

        step.state == StepState.Accepted && step.lastDay != null -> {
            texts.write("app.paper_step_until", mapOf("day" to texts.day(step.lastDay)))
        }

        else -> {
            texts.write("app.paper_step_${step.state.name.lowercase()}")
        }
    }
}
