package platform.app.account

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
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
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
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
    Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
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
    Text(texts.write("app.birth_help", mapOf("years" to adultYears)))
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        NumberEntry("app.day", day, SHORT, Modifier.weight(1f)) { day = it }
        NumberEntry("app.month", month, SHORT, Modifier.weight(1f)) { month = it }
        NumberEntry("app.year", year, LONG, Modifier.weight(2f)) { year = it }
    }
    Problem(work)
    Button(
        { work.start { age.give(year, month, day) } },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy && day.isNotEmpty() && month.isNotEmpty() && year.length == LONG,
    ) { Text(texts.write("app.save")) }
}

@Composable
private fun GuardianForm(
    age: OwnAge,
    work: Work,
    language: String,
    adultYears: Int,
) {
    Title("app.guardian")
    Text(LocalTexts.current.write("app.guardian_help", mapOf("years" to adultYears)))
    AskingForm("app.guardian_number", "app.guardian_send_code", work) { age.askGuardian(it, language) }
}

@Composable
private fun GuardianCodeForm(
    age: OwnAge,
    work: Work,
) {
    Title("app.guardian")
    Text(LocalTexts.current.write("app.guardian_code_help"))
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
        Text(LocalTexts.current.write("app.confirm_number_help"))
        AskingForm("app.number", "app.send_code", work) { number.ask(it, language) }
    } else {
        Text(LocalTexts.current.write("app.confirm_code_help"))
        AnsweringForm("app.continue", work, number::change, number::confirm)
    }
}

@Composable
private fun AskingForm(
    label: String,
    action: String,
    work: Work,
    onSend: suspend (String) -> Unit,
) {
    val texts = LocalTexts.current
    var number by rememberSaveable { mutableStateOf("") }

    OutlinedTextField(
        number,
        { number = it },
        Modifier.fillMaxWidth(),
        label = { Text(texts.write(label)) },
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Phone),
        singleLine = true,
    )
    Problem(work)
    Button(
        { work.start { onSend(number) } },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy && number.isNotBlank(),
    ) { Text(texts.write(action)) }
}

@Composable
private fun AnsweringForm(
    action: String,
    work: Work,
    onChange: () -> Unit,
    onConfirm: suspend (String) -> Unit,
) {
    val texts = LocalTexts.current
    var code by rememberSaveable { mutableStateOf("") }

    NumberEntry("app.code", code, MOST_DIGITS, Modifier.fillMaxWidth()) { code = it }
    Problem(work)
    Button(
        { work.start { onConfirm(code) } },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy && code.isNotEmpty(),
    ) { Text(texts.write(action)) }
    TextButton(onChange, enabled = !work.isBusy) { Text(texts.write("app.change_number")) }
}

@Composable
private fun Children(age: OwnAge) {
    val texts = LocalTexts.current
    val children by age.children.collectAsState()
    val work = rememberWork()

    children.forEach { child ->
        val name = child.name ?: texts.write("app.child_without_name")
        Text(texts.write("app.child", mapOf("name" to name)))
        TextButton({ work.start { age.leave(child) } }, enabled = !work.isBusy) {
            Text(texts.write("app.child_stop", mapOf("name" to name)))
        }
    }
    Problem(work)
}

@Composable
private fun Title(key: String) =
    Text(
        LocalTexts.current.write(key),
        Modifier.semantics { heading() },
        style = MaterialTheme.typography.titleMedium,
    )

@Composable
private fun NumberEntry(
    label: String,
    value: String,
    longest: Int,
    modifier: Modifier,
    onChange: (String) -> Unit,
) = OutlinedTextField(
    value,
    { onChange(it.filter(Char::isDigit).take(longest)) },
    modifier,
    label = { Text(LocalTexts.current.write(label)) },
    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
    singleLine = true,
)

private const val SHORT = 2
private const val LONG = 4
private const val MOST_DIGITS = 10
