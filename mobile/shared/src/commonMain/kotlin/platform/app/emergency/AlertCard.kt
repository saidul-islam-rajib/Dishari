package platform.app.emergency

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import platform.app.Parts
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.News
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Question
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.looks.parts.Wrong
import platform.app.settings.SettingValues
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts

@Composable
fun AlertCard(
    parts: Parts,
    settings: SettingValues,
    language: String,
    onCall: (String) -> Unit,
) {
    val texts = LocalTexts.current
    val session by parts.session.state.collectAsState()
    val alert by parts.alerts.current.collectAsState()
    var isAsked by rememberSaveable { mutableStateOf(false) }
    val raised = alert

    when {
        raised != null -> {
            AlertState(raised, parts, settings, onCall)
        }

        session.isSignedIn -> {
            ActionButton(
                texts.write("app.alert_raise"),
                { isAsked = true },
                Modifier.fillMaxWidth(),
                ButtonKind.Quiet,
                EMERGENCY_ICON,
            )
        }

        else -> {
            Words(texts.write("app.alert_need_account"))
        }
    }
    if (isAsked) {
        Question(
            texts.write("app.alert_question"),
            Action(texts.write("app.alert_send")) {
                isAsked = false
                val place = parts.whereabouts.describe(texts, parts.holeMap.copy.value, settings)
                parts.alerts.raise(AlertSource.Button, place, language)
            },
            Action(texts.write("app.not_now")) { isAsked = false },
        ) { Words(texts.write("app.alert_question_help")) }
    }
}

@Composable
private fun AlertState(
    alert: RaisedAlert,
    parts: Parts,
    settings: SettingValues,
    onCall: (String) -> Unit,
) {
    val texts = LocalTexts.current
    val contacts by parts.contacts.all.collectAsState()

    Panel(tone = if (alert.isReceived) Tone.Good else Tone.Warn) {
        alert.refusals.forEach { Wrong(it.explain(texts)) }
        when {
            alert.isRefused -> {}

            alert.isReceived -> {
                News(texts.write("app.alert_received", mapOf("number" to settings.emergencyNumber())))
                if (!alert.isTeamThere) {
                    Wrong(texts.write("app.alert_no_team", mapOf("number" to settings.emergencyNumber())))
                }
                if (alert.messages.isEmpty()) Help(texts.write("app.alert_nobody"))
            }

            else -> {
                News(texts.write("app.alert_sending"))
            }
        }
        RowList(alert.messages) { message ->
            val number = contacts.firstOrNull { it.id == message.contactId }?.number

            ListRow(
                message.name,
                help = texts.write("app.message_${message.state.name.lowercase()}"),
                lead = { IconBox("phone") },
                onClick = number?.let { { onCall(it) } },
            )
        }
        ReadyMessageState(alert, parts, contacts)
        ActionButton(texts.write("app.alert_done"), parts.alerts::close, kind = ButtonKind.Plain)
    }
}

@Composable
private fun ReadyMessageState(
    alert: RaisedAlert,
    parts: Parts,
    contacts: List<EmergencyContact>,
) {
    val texts = LocalTexts.current
    val work = rememberWork(alert.id)
    var opened by rememberSaveable(alert.id) { mutableStateOf(emptyList<String>()) }
    var isFailed by rememberSaveable(alert.id) { mutableStateOf(false) }
    val untold = alert.untold(contacts)
    val right by parts.alerts.right.collectAsState()

    if (untold.isEmpty()) return
    Words(texts.write("app.untold", mapOf("names" to untold.joinToString { it.name })))
    if (right == SmsRight.Given) {
        Help(texts.write("app.untold_phone_sends"))
    }
    if (isFailed) Wrong(texts.write("app.message_not_opened"))
    if (opened.isNotEmpty()) {
        News(texts.write("app.message_press_send"))
        ActionButton(
            texts.write("app.message_was_sent"),
            {
                parts.alerts.markTold(opened)
                opened = emptyList()
            },
            Modifier.fillMaxWidth(),
        )
    }
    ActionButton(
        texts.write("app.message_open"),
        {
            work.start {
                val asked = untold.map { it.id }
                val result = parts.alerts.openReady()
                isFailed = result == ReadyMessage.NotSent
                opened = if (result == ReadyMessage.Unknown) asked else emptyList()
            }
        },
        Modifier.fillMaxWidth(),
        if (opened.isEmpty()) ButtonKind.Main else ButtonKind.Quiet,
        "message-circle",
        !work.isBusy,
    )
}
