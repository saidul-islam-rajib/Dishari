package platform.app.accident

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalUriHandler
import kotlinx.datetime.DateTimeUnit
import kotlinx.datetime.minus
import org.jetbrains.compose.resources.decodeToImageBitmap
import platform.app.Device
import platform.app.Parts
import platform.app.account.Problem
import platform.app.emergency.describe
import platform.app.emergency.dial
import platform.app.emergency.nearestRoad
import platform.app.emergency.officesFor
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Chips
import platform.app.looks.parts.EmptyPlace
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Stepper
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.looks.parts.Wrong
import platform.app.looks.parts.rounded
import platform.app.reporting.ShotKind
import platform.app.reporting.Shots
import platform.app.settings.SettingValues
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.clock
import platform.app.texts.day
import kotlin.time.Clock
import kotlin.uuid.Uuid

private const val NEW = "new"
private const val LONGEST_LINE = 200
private const val LONGEST_WORDS = 2000

@Composable
fun AccidentPages(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    onAccount: () -> Unit,
    onClose: () -> Unit,
) {
    var opened by rememberSaveable { mutableStateOf<String?>(null) }
    val reports by parts.accidents.reports.collectAsState(emptyList())
    val report = reports.find { it.id == opened }
    val close = { opened = null }

    when {
        opened == NEW -> AccidentForm(device, parts, settings, language, close) { opened = it }
        report != null -> CheckPage(report, device, parts, settings, language, onAccount, close)
        else -> AccidentList(reports, onClose) { opened = it }
    }
}

@Composable
private fun AccidentList(
    reports: List<AccidentReport>,
    onClose: () -> Unit,
    onOpen: (String) -> Unit,
) {
    val texts = LocalTexts.current

    Page(
        title = texts.write("app.accident"),
        help = texts.write("app.accident_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        ActionButton(texts.write("app.accident_new"), { onOpen(NEW) }, Modifier.fillMaxWidth(), icon = "file-text")
        Group(texts.write("app.accident_kept")) {
            if (reports.isEmpty()) EmptyPlace(texts.write("app.accident_none"))
            RowList(reports) { report ->
                ListRow(
                    texts.whenWas(report),
                    help = report.place.ifBlank { null },
                    lead = { IconBox("file-text") },
                    onClick = { onOpen(report.id) },
                )
            }
        }
    }
}

@Composable
private fun AccidentForm(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    onClose: () -> Unit,
    onKept: (String) -> Unit,
) {
    val texts = LocalTexts.current
    val map by parts.holeMap.copy.collectAsState()
    val talks by parts.talks.talks.collectAsState()
    val types = remember(map.types) { parts.guide.typesOn(map).map { it.key } }
    val found =
        remember {
            parts.whereabouts.describe(texts, map, settings)?.let { place ->
                texts
                    .write(
                        "app.accident_found_place",
                        mapOf(
                            "words" to place.words.orEmpty(),
                            "latitude" to place.latitude,
                            "longitude" to place.longitude,
                        ),
                    ).trim()
            }
        }
    val road =
        remember {
            parts.whereabouts.last.value
                ?.let { map.nearestRoad(it, settings)?.name }
        }
    var time by rememberSaveable { mutableStateOf(texts.clock(Clock.System.now())) }
    val today = remember { Clock.System.now().toDay() }
    var daysAgo by rememberSaveable { mutableIntStateOf(0) }
    var place by rememberSaveable { mutableStateOf("") }
    var roadProblem by rememberSaveable { mutableStateOf<String?>(null) }
    var words by rememberSaveable { mutableStateOf("") }
    var question by rememberSaveable { mutableStateOf<Long?>(null) }
    var shots by rememberSaveable { mutableStateOf(emptyList<String>()) }
    val close = {
        shots.forEach(device.accidents::delete)
        onClose()
    }

    Page(title = texts.write("app.accident_new"), back = Action(texts.write("app.back"), close)) {
        Notice(texts.write("app.accident_nobody_yet"), icon = "shield-check")
        Stepper(
            texts.write("app.accident_day"),
            texts.day(today.minus(daysAgo, DateTimeUnit.DAY)),
            Action(texts.write("app.accident_earlier")) { daysAgo++ },
            Action(texts.write("app.accident_later_day")) { daysAgo-- },
            hasMore = daysAgo > 0,
        )
        Entry(texts.write("app.accident_time"), time) { time = it.take(LONGEST_LINE) }
        Entry(
            texts.write("app.accident_place"),
            place,
            help = texts.write("app.accident_place_help"),
            isLong = true,
        ) { place = it.take(LONGEST_LINE) }
        if (found != null && place != found) {
            ActionButton(
                texts.write("app.accident_use_place"),
                { place = found },
                kind = ButtonKind.Quiet,
                icon = "locate-fixed",
            )
        }
        Group(texts.write("app.accident_road")) {
            Chips(
                listOf(null) + types,
                roadProblem,
                { key -> key?.let { parts.guide.nameOf(it, map, language) } ?: texts.write("app.accident_road_none") },
            ) { roadProblem = it }
        }
        Entry(
            texts.write("app.accident_words"),
            words,
            help = texts.write("app.accident_words_help"),
            isLong = true,
        ) { words = it.take(LONGEST_WORDS) }
        if (talks.isNotEmpty()) {
            Group(texts.write("app.accident_question")) {
                Chips(
                    listOf(null) + talks.map { it.ticket.number },
                    question,
                    { number ->
                        number?.let { texts.write("app.talk_number", mapOf("number" to it)) }
                            ?: texts.write("app.accident_question_none")
                    },
                ) { question = it }
            }
        }
        Group(texts.write("app.accident_pictures")) {
            Help(texts.write("app.accident_pictures_help"))
            Shots(
                device,
                settings,
                shots,
                parts.guide.limits.mostFiles,
                device.accidents,
                device.camera.kinds.intersect(setOf(ShotKind.Picture)),
            ) { shots = it }
        }
        ActionButton(
            texts.write("app.accident_check"),
            {
                val report =
                    AccidentReport(
                        id = Uuid.random().toString(),
                        madeAt = Clock.System.now(),
                        day = today.minus(daysAgo, DateTimeUnit.DAY),
                        time = time.trim(),
                        place = place.trim(),
                        road = road.takeIf { found != null && place == found },
                        roadProblem = roadProblem,
                        words = words.trim(),
                        question = question,
                        pictures = shots.map { AccidentPicture(it) },
                    )
                parts.accidents.keep(report)
                onKept(report.id)
            },
            Modifier.fillMaxWidth(),
        )
    }
}

@Composable
private fun CheckPage(
    report: AccidentReport,
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    onAccount: () -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val map by parts.holeMap.copy.collectAsState()
    val session by parts.session.state.collectAsState()
    val book = parts.accidents
    val work = rememberWork(report.id)
    var hasFailed by remember { mutableStateOf(false) }
    val text = texts.write(report, report.roadProblem?.let { parts.guide.nameOf(it, map, language) })
    val hidden = report.pictures.mapNotNull { it.hidden }
    val send = {
        work.start {
            hasFailed = !device.share.open(texts.write("app.accident"), text, hidden.map(book::findPicture))
        }
    }

    Page(title = texts.write("app.accident_check"), back = Action(texts.write("app.back"), onClose)) {
        Help(texts.write("app.accident_check_help"))
        Panel { Words(text) }
        hidden.forEachIndexed { index, name ->
            ReportPicture(book, name, texts.write("app.accident_picture", mapOf("number" to index + 1)))
        }
        report.pictures.mapNotNull { it.problem }.forEach { Wrong(it.explain(texts)) }
        when {
            report.isSettled -> {}

            session.isSignedIn -> {
                Notice(texts.write("app.accident_hide_help", mapOf("count" to report.pictures.size)))
                ActionButton(
                    texts.write(if (work.isBusy) "app.accident_hiding" else "app.accident_hide"),
                    { work.start { book.hideFaces(report.id) } },
                    Modifier.fillMaxWidth(),
                    icon = "shield-check",
                    enabled = !work.isBusy,
                )
            }

            else -> {
                Notice(texts.write("app.accident_pictures_need_account"), tone = Tone.Warn)
                ActionButton(texts.write("app.help_open_account"), onAccount, kind = ButtonKind.Quiet)
            }
        }
        Problem(work)
        if (hasFailed) Wrong(texts.write("app.accident_not_opened"))
        ActionButton(
            texts.write(if (report.isSettled) "app.accident_send" else "app.accident_send_without"),
            { send() },
            Modifier.fillMaxWidth(),
            if (report.isSettled) ButtonKind.Main else ButtonKind.Quiet,
            enabled = !work.isBusy,
        )
        RoadOffices(report.road, parts)
        AidGroup(report, settings)
        ActionButton(
            texts.write("app.accident_delete"),
            {
                book.delete(report)
                onClose()
            },
            Modifier.fillMaxWidth(),
            ButtonKind.Plain,
            "trash-2",
            !work.isBusy,
        )
    }
}

@Composable
private fun RoadOffices(
    road: String?,
    parts: Parts,
) {
    val texts = LocalTexts.current
    val links = LocalUriHandler.current
    val numbers by parts.numbers.offices.collectAsState()
    val offices = numbers.officesFor(road)

    Group(texts.write("app.road_office")) {
        Help(texts.write(if (offices.isEmpty()) "app.road_office_none" else "app.road_office_help"))
        RowList(offices) { office ->
            ListRow(
                office.office,
                help =
                    listOfNotNull(
                        office.number,
                        road?.let { texts.write("app.road_office_road", mapOf("road" to it)) },
                    ).joinToString("\n"),
                lead = { IconBox("phone") },
                onClick = { links.dial(office.number) },
            )
        }
    }
}

@Composable
private fun ReportPicture(
    book: AccidentBook,
    name: String,
    label: String,
) {
    val picture = remember(name) { runCatching { book.readPicture(name).decodeToImageBitmap() }.getOrNull() }

    if (picture == null) {
        Help(label)
    } else {
        Image(picture, label, Modifier.fillMaxWidth().rounded(), contentScale = ContentScale.FillWidth)
    }
}
