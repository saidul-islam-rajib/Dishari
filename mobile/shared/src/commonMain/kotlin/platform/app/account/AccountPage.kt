package platform.app.account

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.text.input.KeyboardType
import kotlinx.coroutines.delay
import platform.app.Parts
import platform.app.emergency.ContactCard
import platform.app.looks.LocalSymbols
import platform.app.looks.Looks
import platform.app.looks.Symbol
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Avatar
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Entry
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Help
import platform.app.looks.parts.News
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Tiles
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.looks.parts.Wrong
import platform.app.shared.FirstLook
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
    modifier: Modifier = Modifier,
) {
    val session by parts.session.state.collectAsState()
    val signUp by parts.signUp.state.collectAsState()
    val work = rememberWork(session.isSignedIn, signUp.requestId, signUp.question, signUp.needsSecond)
    val isConnected by parts.server.isConnected.collectAsState()

    Column(modifier, verticalArrangement = Arrangement.spacedBy(Looks.spaces.normal)) {
        if (!isConnected) {
            Notice(LocalTexts.current.write("app.needs_internet"), tone = Tone.Warn, icon = "wifi-off")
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
    if (state.account == null) FirstLook(work) { work.start { session.readAccount() } }
    state.account?.let {
        Panel(tone = Tone.Good) {
            Row(
                horizontalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Avatar(it.name)
                Column(Modifier.weight(1f)) {
                    GroupTitle(it.name)
                    listOfNotNull(it.number, it.email).forEach { contact -> Words(contact) }
                }
            }
        }
    }
    StepCards(parts.steps)
    AgeCard(
        parts.age,
        parts.number,
        state.account?.number != null,
        language,
        settings.wholeNumber("accounts.adult_years"),
    )
    QuickSignInCard(parts.quick, settings, state.account?.name)
    SecondLockCard(parts.secondLock, state.account?.number != null, language)
    ContactCard(parts.contacts, parts.sms, settings, state.account?.number != null, language)
    if (state.account != null) Problem(work)
    ActionButton(
        texts.write("app.sign_out"),
        { work.start { session.signOut() } },
        Modifier.fillMaxWidth(),
        ButtonKind.Quiet,
        "log-out",
        !work.isBusy,
    )
    ActionButton(
        texts.write("app.sign_out_everywhere"),
        { work.start { session.signOut(everywhere = true) } },
        Modifier.fillMaxWidth(),
        ButtonKind.Plain,
        enabled = !work.isBusy,
    )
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
        Wrong(texts.write("app.signed_out"))
    }
    QuickSignInButton(parts.quick, settings, isConnected)
    Help(texts.write("app.sign_up_help"))
    when (contact) {
        Contact.Number -> {
            ContactEntry("app.number", state.number, KeyboardType.Phone, ContentType.PhoneNumber, send) {
                signUp.type(number = it)
            }
        }

        Contact.Email -> {
            ContactEntry("app.email", state.email, KeyboardType.Email, ContentType.EmailAddress, send) {
                signUp.type(email = it)
            }
        }
    }
    if (open.size > 1) {
        WayChoice(open, state.way?.takeIf { it in open } ?: open.first(), signUp::choose)
    }
    Problem(work)
    ActionButton(
        texts.write("app.send_code"),
        send,
        Modifier.fillMaxWidth(),
        enabled = isConnected && !work.isBusy && state.read(contact).isNotBlank(),
    )
    (ways.contacts - contact).forEach {
        ActionButton(
            texts.write("app.use_${it.name.lowercase()}"),
            { signUp.choose(it) },
            Modifier.fillMaxWidth(),
            ButtonKind.Plain,
            enabled = !work.isBusy,
        )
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

    Strong(texts.write("app.get_code_by"))
    Tiles(ways, chosen, { texts.write(nameWay(it)) }, { WaySymbol(it) }, onChoose = onChoose)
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

    Notice(explainSending(texts, state), icon = "message-circle")
    ContactEntry(
        "app.code",
        state.code,
        KeyboardType.Number,
        ContentType.SmsOtpCode,
        confirm,
    ) { signUp.type(code = it) }

    if (state.question != NameQuestion.None) {
        News(texts.write(explain(state.question), mapOf("address" to state.address)))
        ContactEntry("app.person_name", state.name, KeyboardType.Text, ContentType.PersonFullName, confirm) {
            signUp.type(name = it)
        }
    }
    if (state.needsSecond) SecondCodeForm(signUp, state, language, isConnected, confirm)
    Problem(work)
    ActionButton(
        texts.write("app.continue"),
        confirm,
        Modifier.fillMaxWidth(),
        enabled = isConnected && !work.isBusy && state.isFilled,
    )

    if (state.question == NameQuestion.Owner) {
        ActionButton(
            texts.write("app.not_my_account"),
            signUp::isNotMine,
            Modifier.fillMaxWidth(),
            ButtonKind.Quiet,
            enabled = !work.isBusy,
        )
    }

    OtherWays(parts, state, work, language, isConnected)
    ActionButton(
        texts.write("app.change_${state.sentTo.name.lowercase()}"),
        signUp::changeAddress,
        Modifier.fillMaxWidth(),
        ButtonKind.Plain,
        enabled = !work.isBusy,
    )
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
        Help(texts.write("app.code_wait", mapOf("seconds" to wait)))
        return
    }

    Strong(texts.write("app.code_missing"))
    state.channels.map { it to "app.code_${it.lowercase()}" }.filter { texts.knows(it.second) }.forEach { (way, name) ->
        ActionButton(
            texts.write(name),
            { work.start { parts.signUp.askAgain(way, language) } },
            Modifier.fillMaxWidth(),
            ButtonKind.Quiet,
            LocalSymbols.current.way(way),
            isConnected && !work.isBusy,
        )
    }
    settings.text(SUPPORT_NUMBER).takeIf(String::isNotBlank)?.let {
        Help(texts.write("app.code_support", mapOf("support" to it)))
    }
}

@Composable
private fun WaySymbol(way: String) = Symbol(LocalSymbols.current.way(way))

@Composable
internal fun ContactEntry(
    label: String,
    value: String,
    keyboard: KeyboardType,
    content: ContentType,
    onDone: () -> Unit,
    onChange: (String) -> Unit,
) = Entry(LocalTexts.current.write(label), value, Modifier, keyboard, content, onDone = onDone, onChange = onChange)

@Composable
internal fun Problem(work: Work) {
    val texts = LocalTexts.current

    work.problems.forEach { Wrong(it.explain(texts)) }
}
