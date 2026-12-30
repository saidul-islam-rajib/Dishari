package platform.app.emergency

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
import platform.app.account.Problem
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Badge
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Tone
import platform.app.settings.SettingValues
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts

private val ContactState.tone: Tone
    get() =
        when (this) {
            ContactState.Waiting -> Tone.Warn
            ContactState.Agreed -> Tone.Good
            ContactState.Stopped -> Tone.Sunk
        }

@Composable
fun ContactCard(
    book: ContactBook,
    sms: PhoneSms,
    settings: SettingValues,
    hasNumber: Boolean,
    language: String,
) {
    val texts = LocalTexts.current
    val contacts by book.all.collectAsState()
    val most = settings.wholeNumber("emergency.most_contacts")
    val reading = rememberWork()

    LaunchedEffect(Unit) { reading.run { book.refresh() } }
    Group(texts.write("app.contacts")) {
        Help(texts.write("app.contacts_help", mapOf("most" to most)))
        if (contacts.isNotEmpty()) SmsState(sms)
        contacts.forEach { ContactPanel(it, book, settings, language) }
        when {
            !hasNumber -> Help(texts.write("app.contacts_need_number"))
            contacts.size < most -> NewContactForm(book, language)
            else -> Help(texts.write("app.contacts_full"))
        }
    }
}

@Composable
private fun SmsState(sms: PhoneSms) {
    val texts = LocalTexts.current
    val right by sms.right.collectAsState()

    Help(texts.write(if (right == SmsRight.Given) "app.sms_given" else "app.sms_ready"))
    if (right == SmsRight.NotAsked) {
        ActionButton(texts.write("app.sms_ask"), sms::ask, kind = ButtonKind.Quiet)
    }
}

@Composable
private fun ContactPanel(
    contact: EmergencyContact,
    book: ContactBook,
    settings: SettingValues,
    language: String,
) {
    val texts = LocalTexts.current
    val work = rememberWork(contact.id)
    var code by rememberSaveable(contact.id) { mutableStateOf("") }
    val digits = settings.wholeNumber("emergency.contact_code_digits")

    Panel {
        ListRow(contact.name, help = contact.number) {
            Badge(texts.write("app.contact_${contact.state.name.lowercase()}"), tone = contact.state.tone)
        }
        if (contact.state == ContactState.Waiting) {
            if (contact.hasOpenCode) {
                Help(texts.write("app.contact_code_help", mapOf("name" to contact.name)))
                Entry(
                    texts.write("app.contact_code", mapOf("name" to contact.name)),
                    code,
                    keyboard = KeyboardType.Number,
                ) { typed -> code = typed.filter(Char::isDigit).take(digits) }
                ActionButton(
                    texts.write("app.contact_agree", mapOf("name" to contact.name)),
                    { work.start { book.agree(contact, code) } },
                    Modifier.fillMaxWidth(),
                    enabled = !work.isBusy && code.length == digits,
                )
            } else {
                Help(texts.write("app.contact_code_over"))
            }
            ActionButton(
                texts.write("app.contact_ask_again", mapOf("name" to contact.name)),
                {
                    work.start {
                        book.askAgain(contact, language)
                        code = ""
                    }
                },
                kind = ButtonKind.Quiet,
                enabled = !work.isBusy,
            )
        }
        Problem(work)
        ActionButton(
            texts.write("app.contact_remove", mapOf("name" to contact.name)),
            { work.start { book.remove(contact) } },
            kind = ButtonKind.Plain,
            enabled = !work.isBusy,
        )
    }
}

@Composable
private fun NewContactForm(
    book: ContactBook,
    language: String,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    var name by rememberSaveable { mutableStateOf("") }
    var number by rememberSaveable { mutableStateOf("") }

    Entry(texts.write("app.contact_name"), name) { name = it }
    Entry(
        texts.write("app.contact_number"),
        number,
        keyboard = KeyboardType.Phone,
        content = ContentType.PhoneNumber,
    ) { number = it }
    Problem(work)
    ActionButton(
        texts.write("app.contact_ask"),
        {
            work.start {
                book.ask(name, number, language)
                name = ""
                number = ""
            }
        },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy && name.isNotBlank() && number.isNotBlank(),
    )
}
