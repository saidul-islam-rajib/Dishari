package platform.app.account

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.text.input.KeyboardType
import platform.app.looks.Looks
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.News
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Words
import platform.app.shared.FirstLook
import platform.app.shared.Work
import platform.app.shared.rememberWork
import platform.app.support.tryOpen
import platform.app.texts.LocalTexts

@Composable
fun SecondLockCard(
    secondLock: SecondLock,
    hasNumber: Boolean,
    language: String,
) {
    val texts = LocalTexts.current
    val state by secondLock.state.collectAsState()
    val reading = rememberWork()
    val work = rememberWork(state.facts, state.key, state.requestId)

    LaunchedEffect(Unit) { reading.run { secondLock.read() } }
    val facts = state.facts

    if (facts == null) {
        Panel {
            Group(texts.write("app.second_lock")) { FirstLook(reading) { reading.start(secondLock::read) } }
        }
        return
    }
    val help = if (facts.isOn) "app.second_lock_on" else "app.second_lock_help"

    Panel {
        Group(texts.write("app.second_lock"), help = texts.write(help)) {
            Column(verticalArrangement = Arrangement.spacedBy(Looks.spaces.medium)) {
                when {
                    state.spareCodes.isNotEmpty() -> {
                        SpareCodeList(state.spareCodes, secondLock::forgetSpareCodes)
                    }

                    facts.isOn -> {
                        Words(texts.write("app.spare_codes_left", mapOf("count" to facts.spareCodesLeft)))
                        if (hasNumber) BackupNumber(secondLock, state, work, language)
                        TurnOffForm(secondLock)
                    }

                    else -> {
                        TurnOnForm(secondLock, state.key, work)
                    }
                }
            }
        }
    }
}

@Composable
private fun TurnOnForm(
    secondLock: SecondLock,
    key: SecondLockKey?,
    work: Work,
) {
    val texts = LocalTexts.current
    val links = LocalUriHandler.current
    var code by rememberSaveable { mutableStateOf("") }

    if (key == null) {
        Problem(work)
        ActionButton(
            texts.write("app.second_lock_start"),
            { work.start { secondLock.prepare() } },
            Modifier.fillMaxWidth(),
            ButtonKind.Quiet,
            enabled = !work.isBusy,
        )
        return
    }

    Help(texts.write("app.second_lock_key_help"))
    SelectionContainer { Strong(key.key) }
    ActionButton(
        texts.write("app.second_lock_open_app"),
        { links.tryOpen(key.address) },
        Modifier.fillMaxWidth(),
        ButtonKind.Quiet,
    )
    CodeEntry("app.second_code", code) { code = it }
    Problem(work)
    ActionButton(
        texts.write("app.second_lock_turn_on"),
        { work.start { secondLock.turnOn(code) } },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy && code.isNotBlank(),
    )
    ActionButton(texts.write("app.report_cancel"), secondLock::stop, kind = ButtonKind.Plain, enabled = !work.isBusy)
}

@Composable
private fun SpareCodeList(
    codes: List<String>,
    onKept: () -> Unit,
) {
    val texts = LocalTexts.current

    News(texts.write("app.spare_codes_help"))
    SelectionContainer {
        Column { codes.forEach { Strong(it) } }
    }
    ActionButton(texts.write("app.spare_codes_kept"), onKept, Modifier.fillMaxWidth())
}

@Composable
private fun BackupNumber(
    secondLock: SecondLock,
    state: SecondLockState,
    work: Work,
    language: String,
) {
    val texts = LocalTexts.current

    Strong(texts.write("app.backup_number"))
    if (state.requestId == null) {
        val known = state.facts?.backupNumber
        Help(known ?: texts.write("app.backup_number_help"))
        AskingForm("app.backup_number_new", "app.send_code", work) { secondLock.askBackup(it, language) }
    } else {
        Help(texts.write("app.backup_code_help"))
        AnsweringForm("app.continue", work, secondLock::changeBackup, secondLock::confirmBackup)
    }
}

@Composable
private fun TurnOffForm(secondLock: SecondLock) {
    val texts = LocalTexts.current
    val work = rememberWork()
    var isOpen by rememberSaveable { mutableStateOf(false) }
    var code by rememberSaveable { mutableStateOf("") }

    if (isOpen) {
        CodeEntry("app.second_or_spare_code", code) { code = it }
        Problem(work)
    }
    ActionButton(
        texts.write("app.second_lock_turn_off"),
        { if (isOpen) work.start { secondLock.turnOff(code) } else isOpen = true },
        Modifier.fillMaxWidth(),
        ButtonKind.Quiet,
        enabled = !work.isBusy && (!isOpen || code.isNotBlank()),
    )
}

@Composable
internal fun SecondCodeForm(
    signUp: SignUp,
    state: SignUpState,
    language: String,
    isConnected: Boolean,
    onDone: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork(state.secondRequestId)
    var isLost by rememberSaveable { mutableStateOf(false) }
    val isAsked = state.secondRequestId != null

    News(texts.write(if (isAsked) "app.backup_code_sent" else "app.second_code_needed"))
    ContactEntry(
        if (isAsked) "app.backup_code" else "app.second_or_spare_code",
        state.secondCode,
        KeyboardType.Text,
        ContentType.SmsOtpCode,
        onDone,
    ) { signUp.type(secondCode = it) }

    when {
        isAsked -> {
            ActionButton(texts.write("app.use_authenticator"), signUp::useApp, kind = ButtonKind.Plain)
        }

        !isLost -> {
            ActionButton(texts.write("app.authenticator_lost"), { isLost = true }, kind = ButtonKind.Plain)
        }

        !state.hasBackup -> {
            Help(texts.write("app.authenticator_lost_help"))
        }

        else -> {
            Help(texts.write("app.backup_ask_help"))
            ContactEntry(
                "app.backup_number",
                state.backupNumber,
                KeyboardType.Phone,
                ContentType.PhoneNumber,
                {},
            ) { signUp.type(backupNumber = it) }
            Problem(work)
            ActionButton(
                texts.write("app.backup_send"),
                { work.start { signUp.askBackup(language) } },
                Modifier.fillMaxWidth(),
                ButtonKind.Quiet,
                enabled = isConnected && !work.isBusy && state.backupNumber.isNotBlank(),
            )
        }
    }
}

@Composable
private fun CodeEntry(
    label: String,
    value: String,
    onChange: (String) -> Unit,
) = Entry(LocalTexts.current.write(label), value, content = ContentType.SmsOtpCode, onChange = onChange)
