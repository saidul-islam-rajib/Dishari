package platform.app.account

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.contentType
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.delay
import platform.app.Parts
import platform.app.shared.Work
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import kotlin.time.Duration.Companion.seconds

private const val SUPPORT_NUMBER = "support.number"

@Composable
fun AccountPage(
    parts: Parts,
    language: String,
) {
    val session by parts.session.state.collectAsState()
    val signUp by parts.signUp.state.collectAsState()
    val work = rememberWork(session.isSignedIn, signUp.requestId, signUp.question)
    val isConnected by parts.server.isConnected.collectAsState()

    Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
        if (!isConnected) {
            Text(
                LocalTexts.current.write("app.needs_internet"),
                Modifier.semantics { liveRegion = LiveRegionMode.Polite },
            )
        }
        when {
            session.isSignedIn -> OwnAccount(parts, language, work)
            signUp.requestId == null -> NumberForm(parts.signUp, session.wasEnded, language, work, isConnected)
            else -> CodeForm(parts, language, work, isConnected)
        }
    }
}

@Composable
private fun OwnAccount(
    parts: Parts,
    language: String,
    work: Work,
) {
    val texts = LocalTexts.current
    val session = parts.session
    val settings by parts.settings.values.collectAsState()
    val state by session.state.collectAsState()

    LaunchedEffect(Unit) { if (state.account == null) work.run { session.readAccount() } }
    state.account?.let {
        Text(it.name, style = MaterialTheme.typography.titleLarge)
        it.number?.let { number -> Text(number) }
    }
    StepCards(parts.steps)
    AgeCard(parts.age, language, settings.wholeNumber("accounts.adult_years"))
    Problem(work)
    OutlinedButton({ work.start { session.signOut() } }, Modifier.fillMaxWidth(), enabled = !work.isBusy) {
        Text(texts.write("app.sign_out"))
    }
    TextButton(
        { work.start { session.signOut(everywhere = true) } },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy,
    ) {
        Text(texts.write("app.sign_out_everywhere"))
    }
}

@Composable
private fun NumberForm(
    signUp: SignUp,
    wasEnded: Boolean,
    language: String,
    work: Work,
    isConnected: Boolean,
) {
    val texts = LocalTexts.current
    val state by signUp.state.collectAsState()
    val send = { work.start { signUp.askCode(language) } }

    if (wasEnded) {
        Text(texts.write("app.signed_out"), color = MaterialTheme.colorScheme.error)
    }
    Text(texts.write("app.sign_up_help"))
    Entry("app.number", state.number, KeyboardType.Phone, ContentType.PhoneNumber, send) { signUp.type(number = it) }
    Problem(work)
    Button(send, Modifier.fillMaxWidth(), enabled = isConnected && !work.isBusy && state.number.isNotBlank()) {
        Text(texts.write("app.send_code"))
    }
}

@Composable
private fun CodeForm(
    parts: Parts,
    language: String,
    work: Work,
    isConnected: Boolean,
) {
    val texts = LocalTexts.current
    val signUp = parts.signUp
    val state by signUp.state.collectAsState()
    val confirm = {
        work.start {
            signUp.confirm()
        }
    }
    val isFilled = state.code.isNotBlank() && (state.question == NameQuestion.None || state.name.isNotBlank())

    Text(texts.write("app.code_sent", mapOf("digits" to state.digits, "number" to state.number)))
    Entry("app.code", state.code, KeyboardType.Number, ContentType.SmsOtpCode, confirm) { signUp.type(code = it) }

    if (state.question != NameQuestion.None) {
        Text(texts.write(explain(state.question)), Modifier.semantics { liveRegion = LiveRegionMode.Polite })
        Entry("app.person_name", state.name, KeyboardType.Text, ContentType.PersonFullName, confirm) {
            signUp.type(name = it)
        }
    }
    Problem(work)
    Button(confirm, Modifier.fillMaxWidth(), enabled = isConnected && !work.isBusy && isFilled) {
        Text(texts.write("app.continue"))
    }

    if (state.question == NameQuestion.Owner) {
        OutlinedButton(signUp::isNotMine, Modifier.fillMaxWidth(), enabled = !work.isBusy) {
            Text(texts.write("app.not_my_account"))
        }
    }

    OtherWays(parts, state, work, language, isConnected)
    TextButton(signUp::changeNumber, enabled = !work.isBusy) { Text(texts.write("app.change_number")) }
}

private fun explain(question: NameQuestion): String =
    when (question) {
        NameQuestion.Owner -> "app.owner_name"
        NameQuestion.OtherOwner -> "app.other_owner"
        else -> "app.new_name"
    }

@Composable
private fun OtherWays(
    parts: Parts,
    state: SignUpState,
    work: Work,
    language: String,
    isConnected: Boolean,
) {
    val texts = LocalTexts.current
    val settings by parts.settings.values.collectAsState()
    var wait by remember(state.resendAt) { mutableLongStateOf(parts.signUp.secondsToWait()) }

    LaunchedEffect(state.resendAt) {
        while (wait > 0) {
            delay(1.seconds)
            wait = parts.signUp.secondsToWait()
        }
    }

    if (wait > 0) {
        Text(texts.write("app.code_wait", mapOf("seconds" to wait)))
        return
    }

    Text(texts.write("app.code_missing"))
    state.channels.map { it to "app.code_${it.lowercase()}" }.filter { texts.knows(it.second) }.forEach { (way, name) ->
        OutlinedButton(
            { work.start { parts.signUp.askAgain(way, language) } },
            Modifier.fillMaxWidth(),
            enabled = isConnected && !work.isBusy,
        ) {
            Text(texts.write(name))
        }
    }
    settings.text(SUPPORT_NUMBER).takeIf(String::isNotBlank)?.let {
        Text(texts.write("app.code_support", mapOf("support" to it)))
    }
}

@Composable
private fun Entry(
    label: String,
    value: String,
    keyboard: KeyboardType,
    content: ContentType,
    onDone: () -> Unit,
    onChange: (String) -> Unit,
) = OutlinedTextField(
    value,
    onChange,
    Modifier.fillMaxWidth().semantics { contentType = content },
    label = { Text(LocalTexts.current.write(label)) },
    keyboardOptions = KeyboardOptions(keyboardType = keyboard, imeAction = ImeAction.Done),
    keyboardActions = KeyboardActions(onDone = { onDone() }),
    singleLine = true,
)

@Composable
internal fun Problem(work: Work) {
    val texts = LocalTexts.current

    work.problems.forEach {
        Text(
            it.explain(texts),
            Modifier.semantics { liveRegion = LiveRegionMode.Assertive },
            color = MaterialTheme.colorScheme.error,
        )
    }
}
