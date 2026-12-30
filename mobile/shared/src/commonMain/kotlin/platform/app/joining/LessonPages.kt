package platform.app.joining

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import platform.app.account.Problem
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.Notice
import platform.app.looks.parts.OptionList
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts

@Composable
internal fun LessonPages(
    joining: Joining,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    var round by remember { mutableStateOf(0) }
    val reading = rememberWork(round)
    val sending = rememberWork()
    var lesson by remember { mutableStateOf<Lesson?>(null) }
    var place by rememberSaveable { mutableStateOf(0) }
    var answers by remember { mutableStateOf(emptyMap<String, Int>()) }
    var result by remember { mutableStateOf<LessonResult?>(null) }
    val known = lesson
    val given = result
    val back = Action(texts.write("app.back")) { if (place == 0 || given != null) onClose() else place-- }

    LaunchedEffect(round) { reading.run { lesson = joining.book.readLesson() } }

    if (known == null) {
        Page(title = texts.write("app.lesson"), back = back) {
            if (reading.problems.isEmpty()) {
                Help(texts.write("app.loading"))
            } else {
                Problem(reading)
                ActionButton(texts.write("app.try_again"), { round++ }, kind = ButtonKind.Quiet)
            }
        }
        return
    }

    if (given != null) {
        ResultPage(known, given, joining.language, back) {
            answers = emptyMap()
            result = null
            place = known.pages.size
        }
        return
    }

    val all = known.pages.size + known.questions.size
    val page = known.pages.getOrNull(place)
    val question = known.questions.getOrNull(place - known.pages.size)
    val isLast = place >= all - 1

    Page(
        title = texts.write("app.lesson"),
        help = texts.write("app.lesson_place", mapOf("place" to place + 1, "all" to all)),
        back = back,
        foot = {
            Problem(sending)
            ActionButton(
                texts.write(if (isLast) "app.lesson_finish" else "app.lesson_next"),
                { if (isLast) sending.start { result = joining.book.answer(answers) } else place++ },
                Modifier.fillMaxWidth(),
                enabled = !sending.isBusy && (question == null || question.key in answers),
            )
        },
    ) {
        page?.let { LessonCard(it, joining.language) }
        question?.let { asked ->
            val words = asked.texts.pick(joining.language) ?: return@let
            GroupTitle(words.question)
            OptionList(words.answers, answers[asked.key]) { answers = answers + (asked.key to it) }
        }
    }
}

@Composable
private fun LessonCard(
    page: LessonPage,
    language: String,
) {
    val words = page.texts.pick(language) ?: return

    Panel {
        IconBox(page.icon, tone = Tone.Good)
        GroupTitle(words.title)
        Words(words.body)
    }
}

@Composable
private fun ResultPage(
    lesson: Lesson,
    result: LessonResult,
    language: String,
    back: Action,
    onAgain: () -> Unit,
) {
    val texts = LocalTexts.current
    val counts =
        mapOf("right" to result.right, "all" to lesson.questions.size, "needed" to result.rightNeeded)

    Page(
        title = texts.write("app.lesson"),
        back = back,
        foot = {
            if (result.isPassed) {
                ActionButton(texts.write("app.continue"), back.run, Modifier.fillMaxWidth())
            } else {
                ActionButton(texts.write("app.lesson_again"), onAgain, Modifier.fillMaxWidth())
            }
        },
    ) {
        if (result.isPassed) {
            Notice(texts.write("app.lesson_done", counts), icon = "check")
        } else {
            Notice(texts.write("app.lesson_failed", counts), tone = Tone.Warn, icon = "triangle-alert")
        }
        result.wrong.forEach { wrong ->
            Panel {
                lesson.questions
                    .find { it.key == wrong.question }
                    ?.texts
                    ?.pick(language)
                    ?.let { Strong(it.question) }
                wrong.why.pick(language)?.let { Words(it) }
            }
        }
    }
}
