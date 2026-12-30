package platform.app.support

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalUriHandler
import kotlinx.coroutines.delay
import platform.app.Device
import platform.app.Parts
import platform.app.accident.AccidentPages
import platform.app.account.Problem
import platform.app.emergency.EMERGENCY_ICON
import platform.app.emergency.HelpSignalsPage
import platform.app.emergency.MEDICAL_ICON
import platform.app.emergency.MedicalPage
import platform.app.emergency.dial
import platform.app.looks.Looks
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Badge
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Chips
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Strong
import platform.app.looks.parts.SwitchRow
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.looks.parts.Wrong
import platform.app.settings.SettingValues
import platform.app.shared.ListLook
import platform.app.shared.Work
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.clockOfHour
import platform.app.texts.moment
import kotlin.time.Duration.Companion.seconds

private const val NEW = "new"
private const val ACCIDENT = "accident"
private const val SIGNALS = "signals"
private const val MEDICAL = "medical"
private const val VISITS = "visits"
private const val REAL_MESSAGES = "real-messages"
private const val SUPPORT_NUMBER = "support.number"
private val WITHOUT_ACCOUNT = setOf(ACCIDENT, SIGNALS, MEDICAL, REAL_MESSAGES)

private val TalkState.tone: Tone
    get() =
        when (this) {
            TalkState.Open -> Tone.Warn
            TalkState.Answered -> Tone.Good
            TalkState.Closed -> Tone.Sunk
        }

@Composable
fun HelpPage(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    onEmergency: () -> Unit,
    onAccount: () -> Unit,
) {
    var opened by rememberSaveable { mutableStateOf<String?>(null) }
    val session by parts.session.state.collectAsState()
    val talks by parts.talks.talks.collectAsState()
    val waiting by parts.talks.waiting.collectAsState()
    val reading = rememberWork()
    val close = { opened = null }
    val chosen = opened.takeIf { session.isSignedIn || it in WITHOUT_ACCOUNT }

    if (session.isSignedIn) {
        LaunchedEffect(Unit) {
            while (true) {
                reading.run(parts.talks::look)
                delay(settings.wholeNumber("tickets.look_seconds").seconds)
            }
        }
    }

    when (chosen) {
        null -> {
            HelpHome(parts, settings, talks, waiting, reading, onEmergency, onAccount) { opened = it }
        }

        ACCIDENT -> {
            AccidentPages(device, parts, settings, language, onAccount, close)
        }

        SIGNALS -> {
            HelpSignalsPage(device, parts, settings, onAccount, close)
        }

        MEDICAL -> {
            MedicalPage(device, parts, settings, close)
        }

        REAL_MESSAGES -> {
            RealMessagesPage(parts.realMessages, parts.talks, session.isSignedIn, onAccount, { opened = it }, close)
        }

        VISITS -> {
            VisitPages(parts.visits, settings, close)
        }

        NEW -> {
            NewTalkPage(parts.talks, settings, session.account?.number != null, onEmergency, close)
        }

        else -> {
            val talk = talks.find { it.ticket.id == chosen }
            val words = waiting.filter { it.talkId == chosen }

            if (talk == null && words.isEmpty()) {
                LaunchedEffect(chosen) { close() }
            } else {
                TalkPage(chosen, talk, words, parts.talks, settings, close)
            }
        }
    }
}

@Composable
private fun HurtNotice(onEmergency: () -> Unit) {
    val texts = LocalTexts.current

    Notice(texts.write("app.hurt_question"), tone = Tone.Bad, icon = EMERGENCY_ICON) {
        ActionButton(
            texts.write("app.hurt_open"),
            onEmergency,
            Modifier.fillMaxWidth(),
            ButtonKind.Bad,
            EMERGENCY_ICON,
        )
    }
}

@Composable
private fun HelpHome(
    parts: Parts,
    settings: SettingValues,
    talks: List<Talk>,
    waiting: List<WaitingWords>,
    reading: Work,
    onEmergency: () -> Unit,
    onAccount: () -> Unit,
    onOpen: (String) -> Unit,
) {
    val texts = LocalTexts.current
    val links = LocalUriHandler.current
    val session by parts.session.state.collectAsState()
    val number = settings.text(SUPPORT_NUMBER)
    val unsent = waiting.filter { it.start != null }

    Page(title = texts.write("app.help"), help = texts.supportHours(settings)) {
        HurtNotice(onEmergency)
        if (number.isNotBlank()) {
            ListRow(
                texts.write("app.support_call"),
                help = number,
                lead = { IconBox("phone") },
                onClick = { links.dial(number) },
            )
        }
        ListRow(
            texts.write("app.accident"),
            help = texts.write("app.accident_row_help"),
            lead = { IconBox("file-text") },
            onClick = { onOpen(ACCIDENT) },
        )
        ListRow(
            texts.write("app.help_signals"),
            help = texts.write("app.help_signals_row_help"),
            lead = { IconBox("bell") },
            onClick = { onOpen(SIGNALS) },
        )
        if (settings.isOn("medical.is_on")) {
            ListRow(
                texts.write("app.medical"),
                help = texts.write("app.medical_row_help"),
                lead = { IconBox(MEDICAL_ICON) },
                onClick = { onOpen(MEDICAL) },
            )
        }
        ListRow(
            texts.write("app.real_messages"),
            help = texts.write("app.real_messages_row_help"),
            lead = { IconBox(REAL_ICON) },
            onClick = { onOpen(REAL_MESSAGES) },
        )
        if (!session.isSignedIn) {
            Help(texts.write("app.help_sign_in"))
            ActionButton(texts.write("app.help_open_account"), onAccount, Modifier.fillMaxWidth())
            return@Page
        }
        ActionButton(
            texts.write("app.talk_new"),
            { onOpen(NEW) },
            Modifier.fillMaxWidth(),
            icon = "message-circle",
        )
        if (settings.isOn("visits.are_on")) {
            ListRow(
                texts.write("app.visits"),
                help = texts.write("app.visits_row_help"),
                lead = { IconBox(VISIT_ICON) },
                onClick = { onOpen(VISITS) },
            )
        }
        Group(texts.write("app.talks")) {
            ListLook(reading, talks.isEmpty() && unsent.isEmpty(), texts.write("app.talks_none")) {
                reading.start(parts.talks::look)
            }
            RowList(unsent) { words ->
                ListRow(
                    texts.write("app.talk_kind.${words.start?.kind?.name}"),
                    help = words.text.firstLine(),
                    lead = {
                        IconBox(
                            words.start
                                ?.kind
                                ?.icon
                                .orEmpty(),
                        )
                    },
                    onClick = { onOpen(words.talkId) },
                ) { UnsentBadge(words) }
            }
            RowList(talks) { talk ->
                ListRow(
                    texts.write("app.talk_kind.${talk.ticket.kind.name}"),
                    help = texts.about(talk),
                    lead = { IconBox(talk.ticket.kind.icon) },
                    onClick = { onOpen(talk.ticket.id) },
                ) { StateBadge(talk.ticket.state) }
            }
        }
    }
}

@Composable
private fun NewTalkPage(
    box: TalkBox,
    settings: SettingValues,
    hasNumber: Boolean,
    onEmergency: () -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    var kind by rememberSaveable { mutableStateOf(TalkKind.App) }
    var text by rememberSaveable { mutableStateOf("") }
    var wantsCall by rememberSaveable { mutableStateOf(false) }

    Page(title = texts.write("app.talk_new"), back = Action(texts.write("app.back"), onClose)) {
        Group(texts.write("app.talk_about")) {
            Chips(TalkKind.entries, kind, { texts.write("app.talk_kind.${it.name}") }) { kind = it }
        }
        if (kind == TalkKind.Hurt) HurtNotice(onEmergency)
        WordsEntry(texts.write("app.talk_text"), text, settings) { text = it }
        SwitchRow(
            texts.write("app.talk_call"),
            wantsCall && hasNumber,
            hasNumber,
            texts.write(if (hasNumber) "app.talk_call_help" else "app.talk_call_needs_number"),
        ) { wantsCall = it }
        Help(texts.supportHours(settings))
        ActionButton(
            texts.write("app.talk_send"),
            {
                box.ask(kind, text, wantsCall && hasNumber)
                onClose()
            },
            Modifier.fillMaxWidth(),
            enabled = text.isNotBlank(),
        )
    }
}

@Composable
private fun TalkPage(
    id: String,
    talk: Talk?,
    waiting: List<WaitingWords>,
    box: TalkBox,
    settings: SettingValues,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork(id)
    var text by rememberSaveable(id) { mutableStateOf("") }
    val kind = talk?.ticket?.kind ?: waiting.firstNotNullOfOrNull { it.start }?.kind

    Page(title = texts.write("app.talk_kind.${kind?.name}"), back = Action(texts.write("app.back"), onClose)) {
        talk?.let { TalkState(it.ticket) }
        talk?.messages?.forEach { MessagePanel(it) }
        waiting.forEach { UnsentPanel(it, box) }

        if (talk?.ticket?.canGoOn == false) {
            Help(texts.write("app.talk_over"))
            return@Page
        }
        WordsEntry(texts.write("app.talk_more"), text, settings) { text = it }
        ActionButton(
            texts.write("app.talk_send"),
            {
                box.write(id, text)
                text = ""
            },
            Modifier.fillMaxWidth(),
            enabled = text.isNotBlank(),
        )
        Problem(work)
        if (talk != null && talk.ticket.state != TalkState.Closed) {
            ActionButton(
                texts.write("app.talk_close"),
                { work.start { box.close(talk) } },
                Modifier.fillMaxWidth(),
                ButtonKind.Quiet,
                enabled = !work.isBusy,
            )
        }
    }
}

@Composable
private fun WordsEntry(
    label: String,
    text: String,
    settings: SettingValues,
    onChange: (String) -> Unit,
) {
    val longest = settings.wholeNumber("tickets.longest_text")
    Entry(label, text, isLong = true) { onChange(it.take(longest)) }
}

@Composable
private fun TalkState(ticket: TalkFacts) {
    val texts = LocalTexts.current

    FlowRow(
        horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
        verticalArrangement = Arrangement.spacedBy(Looks.spaces.small),
    ) {
        StateBadge(ticket.state)
        Badge(texts.write("app.talk_number", mapOf("number" to ticket.number)), tone = Tone.Sunk)
    }
    if (ticket.state == TalkState.Closed) return
    Help(
        ticket.inCharge
            ?.let { texts.write("app.talk_in_charge", mapOf("person" to it)) }
            ?: texts.write("app.talk_with_team"),
    )
    ticket.answerBy?.let { Help(texts.write("app.talk_answer_by", mapOf("moment" to texts.moment(it)))) }
    if (ticket.wantsCall) Help(texts.write("app.talk_waits_for_call"))
}

@Composable
private fun MessagePanel(message: TalkMessage) {
    val texts = LocalTexts.current

    Panel(tone = if (message.isFromTeam) Tone.Plain else Tone.Good) {
        Strong(
            when {
                !message.isFromTeam -> texts.write("app.talk_you")
                message.name == null -> texts.write("app.talk_team")
                else -> message.name
            },
        )
        Words(message.text)
        Help(texts.moment(message.at))
    }
}

@Composable
private fun UnsentPanel(
    words: WaitingWords,
    box: TalkBox,
) {
    val texts = LocalTexts.current

    Panel(tone = Tone.Sunk) {
        Words(words.text)
        UnsentBadge(words)
        if (words.problems.isEmpty()) {
            Help(texts.write("app.talk_unsent_help"))
        } else {
            words.problems.forEach { Wrong(it.explain(texts)) }
            FlowRow(horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
                ActionButton(texts.write("app.talk_retry"), { box.retry(words) }, kind = ButtonKind.Quiet)
                ActionButton(texts.write("app.talk_discard"), { box.discard(words) }, kind = ButtonKind.Plain)
            }
        }
    }
}

@Composable
private fun UnsentBadge(words: WaitingWords) =
    Badge(
        LocalTexts.current.write(if (words.problems.isEmpty()) "app.talk_unsent" else "app.talk_refused"),
        tone = if (words.problems.isEmpty()) Tone.Warn else Tone.Bad,
    )

@Composable
private fun StateBadge(state: TalkState) =
    Badge(LocalTexts.current.write("app.talk_state.${state.name}"), tone = state.tone)

private fun Texts.about(talk: Talk): String =
    listOfNotNull(
        write("app.talk_number", mapOf("number" to talk.ticket.number)),
        talk.messages
            .lastOrNull()
            ?.text
            ?.firstLine(),
        moment(talk.ticket.changedAt),
    ).joinToString("\n")

private fun String.firstLine(): String = lineSequence().first()

private fun Texts.supportHours(settings: SettingValues): String {
    val opens = clockOfHour(settings.wholeNumber("support.opens_at"))
    val closes = clockOfHour(settings.wholeNumber("support.closes_at"))
    return if (opens == closes) {
        write("app.support_always")
    } else {
        write("app.support_hours", mapOf("from" to opens, "to" to closes))
    }
}
