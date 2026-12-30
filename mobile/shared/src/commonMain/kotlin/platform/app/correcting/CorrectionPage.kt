package platform.app.correcting

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import platform.app.Device
import platform.app.Parts
import platform.app.account.Problem
import platform.app.holemap.Place
import platform.app.looks.DangerSign
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.RowList
import platform.app.looks.parts.SwitchRow
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.maps.PinMap
import platform.app.reporting.Whereabouts
import platform.app.reporting.findStart
import platform.app.reporting.watchPlace
import platform.app.settings.SettingValues
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import kotlin.math.roundToInt
import kotlin.time.Clock
import kotlin.uuid.Uuid

private const val MOST_SHOWN = 12
private const val LONGEST_NAME = 80
private const val LONGEST_NOTE = 500

@Composable
fun CorrectionPage(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    onAccount: () -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val session by parts.session.state.collectAsState()
    val (whereabouts, waitedEnough) = watchPlace(device, parts, settings)
    var found by remember { mutableStateOf<Place?>(null) }
    var chosen by remember { mutableStateOf<Correctable?>(null) }
    var isSent by rememberSaveable { mutableStateOf(false) }

    if (found == null) {
        found = (whereabouts as? Whereabouts.Standing)?.place ?: parts.findStart(settings).takeIf { waitedEnough }
    }
    val here = found
    val subject = chosen

    Page(
        title = texts.write("app.correct"),
        back = Action(texts.write("app.report_cancel")) { if (subject == null || isSent) onClose() else chosen = null },
    ) {
        when {
            isSent -> {
                Notice(texts.write("app.correct_sent"), tone = Tone.Good, icon = "check")
                ActionButton(texts.write("app.correct_done"), onClose, Modifier.fillMaxWidth())
            }

            whereabouts == Whereabouts.Moving -> {
                Notice(texts.write("app.report_stop_first"), tone = Tone.Warn, icon = "octagon-minus")
            }

            !session.isSignedIn -> {
                Notice(texts.write("app.correct_needs_account"))
                ActionButton(texts.write("app.open_account"), onAccount, kind = ButtonKind.Quiet)
            }

            here == null -> {
                Notice(texts.write("app.report_finding"), icon = "locate-fixed")
            }

            subject == null -> {
                SubjectChoice(parts, settings, language, here) { chosen = it }
            }

            else -> {
                CorrectionForm(device, parts, settings, language, subject) { isSent = true }
            }
        }
    }
}

@Composable
private fun SubjectChoice(
    parts: Parts,
    settings: SettingValues,
    language: String,
    here: Place,
    onChoose: (Correctable) -> Unit,
) {
    val texts = LocalTexts.current
    val map by parts.holeMap.copy.collectAsState()
    val near =
        remember(map, here) {
            map.correctableNear(here, settings.number("corrections.near_metres"), Clock.System.now()).take(MOST_SHOWN)
        }

    Group(texts.write("app.correct_what"), help = texts.write("app.correct_help")) {
        if (near.isEmpty()) Words(texts.write("app.correct_none"))
        RowList(near) { (subject, metres) ->
            ListRow(
                parts.nameOf(subject, language),
                help = texts.write("app.correct_away", mapOf("metres" to metres.roundToInt())),
                lead = { Sign(subject, parts.nameOf(subject, language)) },
                onClick = { onChoose(subject) },
            )
        }
        ActionButton(
            texts.write("app.correct_missing"),
            { onChoose(Correctable.Missing(here)) },
            Modifier.fillMaxWidth(),
            ButtonKind.Quiet,
            "plus",
        )
    }
}

@Composable
private fun Sign(
    subject: Correctable,
    name: String,
) = if (subject is Correctable.OfDanger) {
    DangerSign(subject.danger.type, name, Modifier.clearAndSetSemantics {})
} else {
    IconBox("landmark")
}

@Composable
private fun CorrectionForm(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    subject: Correctable,
    onSent: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    val id = rememberSaveable { Uuid.random().toString() }
    val known = (subject as? Correctable.OfLandmark)?.landmark?.name.orEmpty()
    var moved by remember { mutableStateOf<Place?>(null) }
    var name by rememberSaveable { mutableStateOf(known) }
    var note by rememberSaveable { mutableStateOf("") }
    var isOtherSide by rememberSaveable { mutableStateOf(false) }
    val isMissing = subject is Correctable.Missing
    val isDanger = subject is Correctable.OfDanger
    val hasDirection = (subject as? Correctable.OfDanger)?.danger?.direction != null
    val isRenamed = !isDanger && name.trim() != known
    val isReady = (isDanger || name.isNotBlank()) && (isMissing || moved != null || isOtherSide || isRenamed)

    if (!isMissing) Words(parts.nameOf(subject, language))
    Words(texts.write(if (isMissing) "app.correct_pin_new" else "app.correct_pin"))
    PinMap(device, settings, subject.place, showsPerson = true, isMoved = moved != null) { moved = it }
    if (hasDirection) {
        SwitchRow(
            texts.write("app.correct_other_side"),
            isOtherSide,
            help = texts.write("app.correct_other_side_help"),
        ) { isOtherSide = it }
    }
    if (!isDanger) Entry(texts.write("app.correct_name"), name) { name = it.take(LONGEST_NAME) }
    Entry(texts.write("app.report_note"), note, isLong = true) { note = it.take(LONGEST_NOTE) }
    Problem(work)
    ActionButton(
        texts.write("app.correct_send"),
        {
            val place = moved ?: subject.place
            val correction =
                PlaceCorrection(
                    id = id,
                    thing = subject.thing,
                    latitude = place.latitude,
                    longitude = place.longitude,
                    subjectId = subject.id,
                    name = name.trim().takeIf { !isDanger && (isMissing || isRenamed) },
                    otherSide = isOtherSide,
                    note = note.trim().ifEmpty { null },
                )
            work.start {
                parts.session.sendCorrection(correction)
                onSent()
            }
        },
        Modifier.fillMaxWidth(),
        enabled = isReady && !work.isBusy,
    )
    Help(texts.write("app.correct_team_looks"))
}

private val Correctable.thing: CorrectedThing
    get() =
        when (this) {
            is Correctable.OfDanger -> CorrectedThing.Danger
            is Correctable.OfLandmark -> CorrectedThing.Landmark
            is Correctable.Missing -> CorrectedThing.NewLandmark
        }

private val Correctable.id: String?
    get() =
        when (this) {
            is Correctable.OfDanger -> danger.id
            is Correctable.OfLandmark -> landmark.id
            is Correctable.Missing -> null
        }

private fun Parts.nameOf(
    subject: Correctable,
    language: String,
): String =
    when (subject) {
        is Correctable.OfDanger -> {
            val type = subject.danger.type
            holeMap.copy.value.types[type]
                ?.wordsIn(language)
                ?.name ?: type
        }

        is Correctable.OfLandmark -> {
            subject.landmark.name
        }

        is Correctable.Missing -> {
            ""
        }
    }
