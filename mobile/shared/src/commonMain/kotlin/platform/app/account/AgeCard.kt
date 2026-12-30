package platform.app.account

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.text.input.KeyboardType
import platform.app.looks.Looks
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Entry
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Help
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Words
import platform.app.shared.Work
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts

@Composable
fun AgeCard(
    age: OwnAge,
    number: OwnNumber,
    hasNumber: Boolean,
    language: String,
    adultYears: Int,
) {
    val state by age.state.collectAsState()
    val requestId by age.requestId.collectAsState()
    val reading = rememberWork()
    val work = rememberWork(state, requestId)

    LaunchedEffect(Unit) {
        reading.run {
            age.read()
            age.readChildren()
        }
    }
    Column(verticalArrangement = Arrangement.spacedBy(Looks.spaces.medium)) {
        when {
            state == null -> {}

            !hasNumber -> {
                NumberCard(number, language)
            }

            state?.isReady == true -> {}

            state?.stated == false -> {
                BirthDateForm(age, work, adultYears)
            }

            requestId == null -> {
                GuardianForm(age, work, language, adultYears)
            }

            else -> {
                GuardianCodeForm(age, work)
            }
        }
        Children(age)
    }
}

@Composable
private fun BirthDateForm(
    age: OwnAge,
    work: Work,
    adultYears: Int,
) {
    val texts = LocalTexts.current
    var day by rememberSaveable { mutableStateOf("") }
    var month by rememberSaveable { mutableStateOf("") }
    var year by rememberSaveable { mutableStateOf("") }

    Title("app.birth_date")
    Help(texts.write("app.birth_help", mapOf("years" to adultYears)))
    Row(horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
        NumberEntry("app.day", day, SHORT, Modifier.weight(1f)) { day = it }
        NumberEntry("app.month", month, SHORT, Modifier.weight(1f)) { month = it }
        NumberEntry("app.year", year, LONG, Modifier.weight(2f)) { year = it }
    }
    Problem(work)
    ActionButton(
        texts.write("app.save"),
        { work.start { age.give(year, month, day) } },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy && day.isNotEmpty() && month.isNotEmpty() && year.length == LONG,
    )
}

@Composable
private fun GuardianForm(
    age: OwnAge,
    work: Work,
    language: String,
    adultYears: Int,
) {
    Title("app.guardian")
    Help(LocalTexts.current.write("app.guardian_help", mapOf("years" to adultYears)))
    AskingForm("app.guardian_number", "app.guardian_send_code", work) { age.askGuardian(it, language) }
}

@Composable
private fun GuardianCodeForm(
    age: OwnAge,
    work: Work,
) {
    Title("app.guardian")
    Help(LocalTexts.current.write("app.guardian_code_help"))
    AnsweringForm("app.guardian_agree", work, age::changeGuardian, age::confirmGuardian)
}

@Composable
private fun NumberCard(
    number: OwnNumber,
    language: String,
) {
    val requestId by number.requestId.collectAsState()
    val work = rememberWork(requestId)

    Title("app.confirm_number")
    if (requestId == null) {
        Help(LocalTexts.current.write("app.confirm_number_help"))
        AskingForm("app.number", "app.send_code", work) { number.ask(it, language) }
    } else {
        Help(LocalTexts.current.write("app.confirm_code_help"))
        AnsweringForm("app.continue", work, number::change, number::confirm)
    }
}

@Composable
internal fun AskingForm(
    label: String,
    action: String,
    work: Work,
    onSend: suspend (String) -> Unit,
) {
    val texts = LocalTexts.current
    var number by rememberSaveable { mutableStateOf("") }

    Entry(texts.write(label), number, keyboard = KeyboardType.Phone, content = ContentType.PhoneNumber) { number = it }
    Problem(work)
    ActionButton(
        texts.write(action),
        { work.start { onSend(number) } },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy && number.isNotBlank(),
    )
}

@Composable
internal fun AnsweringForm(
    action: String,
    work: Work,
    onChange: () -> Unit,
    onConfirm: suspend (String) -> Unit,
) {
    val texts = LocalTexts.current
    var code by rememberSaveable { mutableStateOf("") }

    NumberEntry("app.code", code, MOST_DIGITS, Modifier.fillMaxWidth()) { code = it }
    Problem(work)
    ActionButton(
        texts.write(action),
        { work.start { onConfirm(code) } },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy && code.isNotEmpty(),
    )
    ActionButton(texts.write("app.change_number"), onChange, kind = ButtonKind.Plain, enabled = !work.isBusy)
}

@Composable
private fun Children(age: OwnAge) {
    val texts = LocalTexts.current
    val children by age.children.collectAsState()
    val work = rememberWork()

    children.forEach { child ->
        val name = child.name ?: texts.write("app.child_without_name")

        Panel {
            Words(texts.write("app.child", mapOf("name" to name)))
            ActionButton(
                texts.write("app.child_stop", mapOf("name" to name)),
                { work.start { age.leave(child) } },
                kind = ButtonKind.Quiet,
                enabled = !work.isBusy,
            )
        }
    }
    Problem(work)
}

@Composable
private fun Title(key: String) = GroupTitle(LocalTexts.current.write(key))

@Composable
private fun NumberEntry(
    label: String,
    value: String,
    longest: Int,
    modifier: Modifier,
    onChange: (String) -> Unit,
) = Entry(LocalTexts.current.write(label), value, modifier, KeyboardType.Number) {
    onChange(it.filter(Char::isDigit).take(longest))
}

private const val SHORT = 2
private const val LONG = 4
private const val MOST_DIGITS = 10
