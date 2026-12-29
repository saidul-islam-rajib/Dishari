package platform.app.account

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Button
import androidx.compose.material3.FilterChip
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
import platform.app.texts.Texts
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
            signUp.requestId == null -> AddressForm(parts, session.wasEnded, language, work, isConnected)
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
        listOfNotNull(it.number, it.email).forEach { contact -> Text(contact) }
    }
    StepCards(parts.steps)
    AgeCard(
        parts.age,
        parts.number,
        state.account?.number != null,
        language,
        settings.wholeNumber("accounts.adult_years"),
    )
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
private fun AddressForm(
    parts: Parts,
    wasEnded: Boolean,
    language: String,
    work: Work,
    isConnected: Boolean,
) {
    val texts = LocalTexts.current
    val signUp = parts.signUp
    val settings by parts.settings.values.collectAsState()
    val state by signUp.state.collectAsState()
    val ways = remember(settings) { SignUpWays(settings) }
    val contact = state.chosen?.takeIf { it in ways.contacts } ?: ways.contacts.firstOrNull() ?: Contact.Number
    val open = ways.list(contact).filter { texts.knows(nameWay(it)) }
    val send = { work.start { signUp.askCode(language, contact, state.way?.takeIf { it in open }) } }

    if (wasEnded) {
        Text(texts.write("app.signed_out"), color = MaterialTheme.colorScheme.error)
    }
    Text(texts.write("app.sign_up_help"))
    when (contact) {
        Contact.Number -> {
            Entry("app.number", state.number, KeyboardType.Phone, ContentType.PhoneNumber, send) {
                signUp.type(number = it)
            }
        }

        Contact.Email -> {
            Entry("app.email", state.email, KeyboardType.Email, ContentType.EmailAddress, send) {
                signUp.type(email = it)
            }
        }
    }
    if (open.size > 1) {
        WayChoice(open, state.way?.takeIf { it in open } ?: open.first(), signUp::choose)
    }
    Problem(work)
    Button(send, Modifier.fillMaxWidth(), enabled = isConnected && !work.isBusy && state.read(contact).isNotBlank()) {
        Text(texts.write("app.send_code"))
    }
    (ways.contacts - contact).forEach {
        TextButton({ signUp.choose(it) }, enabled = !work.isBusy) {
            Text(texts.write("app.use_${it.name.lowercase()}"))
        }
    }
}

private fun nameWay(way: String) = "app.way_${way.lowercase()}"

@Composable
private fun WayChoice(
    ways: List<String>,
    chosen: String,
    onChoose: (String) -> Unit,
) {
    val texts = LocalTexts.current

    Text(texts.write("app.get_code_by"))
    FlowRow(Modifier.selectableGroup(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        ways.forEach { way ->
            FilterChip(way == chosen, { onChoose(way) }, { Text(texts.write(nameWay(way))) })
        }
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

    Text(explainSending(texts, state))
    Entry("app.code", state.code, KeyboardType.Number, ContentType.SmsOtpCode, confirm) { signUp.type(code = it) }

    if (state.question != NameQuestion.None) {
        Text(
            texts.write(explain(state.question), mapOf("address" to state.address)),
            Modifier.semantics {
                liveRegion =
                    LiveRegionMode.Polite
            },
        )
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
    TextButton(signUp::changeAddress, enabled = !work.isBusy) {
        Text(texts.write("app.change_${state.sentTo.name.lowercase()}"))
    }
}

private fun explainSending(
    texts: Texts,
    state: SignUpState,
): String {
    val bySpecificWay = "app.code_sent_${state.sentBy.lowercase()}"
    return texts.write(
        if (texts.knows(bySpecificWay)) bySpecificWay else "app.code_sent",
        mapOf("digits" to state.digits, "address" to state.address),
    )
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
