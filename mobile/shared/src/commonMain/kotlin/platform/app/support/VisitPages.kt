package platform.app.support

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import kotlinx.datetime.TimeZone
import kotlinx.datetime.TimeZoneContext
import kotlinx.datetime.toLocalDateTime
import platform.app.account.Problem
import platform.app.connection.ServerRefusal
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Badge
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Chips
import platform.app.looks.parts.EmptyPlace
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.settings.SettingValues
import platform.app.shared.FirstLook
import platform.app.shared.ListLook
import platform.app.shared.Work
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.clock
import platform.app.texts.day
import platform.app.texts.moment
import kotlin.time.Instant
import kotlin.uuid.Uuid

internal const val VISIT_ICON = "map-pin"
private const val TIME_TAKEN = "offices.time_taken"

private val VisitState.tone: Tone
    get() =
        when (this) {
            VisitState.Booked, VisitState.Came -> Tone.Good
            VisitState.CancelledByOffice -> Tone.Bad
            VisitState.Cancelled, VisitState.Missed -> Tone.Sunk
        }

@Composable
fun VisitPages(
    book: VisitBook,
    settings: SettingValues,
    onClose: () -> Unit,
) {
    var isBooking by rememberSaveable { mutableStateOf(false) }
    var movedId by rememberSaveable { mutableStateOf<String?>(null) }
    val visits by book.visits.collectAsState()
    val moved = visits.find { it.id == movedId }

    val reading = rememberWork()

    LaunchedEffect(Unit) { reading.run(book::look) }

    if (isBooking || moved != null) {
        BookingPage(book, settings, moved) {
            isBooking = false
            movedId = null
        }
        return
    }
    VisitsPage(book, visits, reading, onClose, { isBooking = true }) { movedId = it.id }
}

@Composable
private fun VisitsPage(
    book: VisitBook,
    visits: List<Visit>,
    reading: Work,
    onClose: () -> Unit,
    onBook: () -> Unit,
    onMove: (Visit) -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    val (ahead, before) = visits.partition { it.canChange }

    Page(
        title = texts.write("app.visits"),
        help = texts.write("app.visits_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        Problem(work)
        if (visits.isEmpty() || reading.refusal != null) {
            ListLook(reading, visits.isEmpty(), texts.write("app.visits_none")) { reading.start(book::look) }
        }
        ahead.forEach { visit ->
            VisitPanel(visit)
            ActionButton(
                texts.write("app.visit_move"),
                { onMove(visit) },
                Modifier.fillMaxWidth(),
                enabled = !work.isBusy,
            )
            ActionButton(
                texts.write("app.visit_cancel"),
                { work.start { book.cancel(visit) } },
                Modifier.fillMaxWidth(),
                ButtonKind.Quiet,
                enabled = !work.isBusy,
            )
        }
        if (ahead.isEmpty()) {
            ActionButton(texts.write("app.visit_book"), onBook, Modifier.fillMaxWidth(), icon = VISIT_ICON)
        }
        if (before.isNotEmpty()) {
            Group(texts.write("app.visits_before")) { before.forEach { VisitPanel(it) } }
        }
    }
}

@Composable
private fun VisitPanel(visit: Visit) {
    val texts = LocalTexts.current

    Panel {
        Badge(texts.write("app.visit_state.${visit.state.name}"), tone = visit.state.tone)
        Strong(texts.moment(visit.startsAt))
        Words(visit.office)
        Help(visit.address)
        Help(texts.write("app.visit_number", mapOf("number" to visit.number)))
        visit.about?.let { Words(it) }
        visit.reason?.let { Words(texts.write("app.visit_reason", mapOf("reason" to it))) }
    }
}

@Composable
private fun BookingPage(
    book: VisitBook,
    settings: SettingValues,
    moved: Visit?,
    onDone: () -> Unit,
) {
    val texts = LocalTexts.current
    val id = rememberSaveable { Uuid.random().toString() }
    var round by remember { mutableStateOf(0) }
    val listing = rememberWork(round)
    val sending = rememberWork()
    var offices by remember { mutableStateOf<List<Office>?>(null) }
    var officeId by rememberSaveable { mutableStateOf(moved?.officeId) }
    var times by remember { mutableStateOf<List<Instant>?>(null) }
    var time by remember { mutableStateOf<Instant?>(null) }
    var about by rememberSaveable { mutableStateOf("") }
    val office = offices?.let { all -> all.find { it.id == officeId } ?: all.firstOrNull() }
    val timing = rememberWork(office?.id, round)

    LaunchedEffect(listing) { listing.run { offices = book.listOffices() } }
    LaunchedEffect(timing) {
        time = null
        times = null
        timing.run { office?.let { times = book.listTimes(it.id, moved) } }
    }

    fun send(
        chosen: Office,
        at: Instant,
    ) = sending.start {
        try {
            if (moved == null) book.book(id, chosen.id, at, about) else book.move(moved, chosen.id, at)
        } catch (refusal: ServerRefusal) {
            if (refusal.problems.any { it.code == TIME_TAKEN }) round++
            throw refusal
        }
        onDone()
    }

    Page(
        title = texts.write(if (moved == null) "app.visit_book" else "app.visit_move"),
        back = Action(texts.write("app.back"), onDone),
    ) {
        val reading = if (listing.problems.isEmpty()) timing else listing
        if (reading.refusal != null || (times == null && offices?.isEmpty() != true)) FirstLook(reading) { round++ }
        if (offices?.isEmpty() == true) EmptyPlace(texts.write("app.visit_no_office"))
        if (office == null) return@Page
        if (offices.orEmpty().size > 1) {
            Group(texts.write("app.visit_office")) {
                Chips(offices.orEmpty(), office, { it.name }) { officeId = it.id }
            }
        }
        Panel {
            Strong(office.name)
            Help(office.address)
        }
        times?.let { free -> TimeChoice(free, time) { time = it } }
        if (moved == null) {
            Entry(texts.write("app.visit_about"), about, isLong = true) {
                about = it.take(settings.wholeNumber("visits.longest_about"))
            }
        }
        SendButton(sending, moved != null, time) { send(office, it) }
    }
}

@Composable
private fun TimeChoice(
    free: List<Instant>,
    chosen: Instant?,
    zone: TimeZone = TimeZoneContext.System.currentTimeZone(),
    onChoose: (Instant) -> Unit,
) {
    val texts = LocalTexts.current
    val days = remember(free, zone) { free.groupBy { it.toLocalDateTime(zone).date } }
    var picked by remember(free) { mutableStateOf(days.keys.firstOrNull()) }
    val day = picked

    if (day == null) {
        EmptyPlace(texts.write("app.visit_no_time"))
        return
    }
    Group(texts.write("app.visit_day")) { Chips(days.keys.toList(), day, texts::day) { picked = it } }
    Group(texts.write("app.visit_time")) {
        Chips(days.getValue(day), chosen, { at -> at?.let { texts.clock(it, zone) }.orEmpty() }) { it?.let(onChoose) }
    }
}

@Composable
private fun SendButton(
    work: Work,
    isMove: Boolean,
    time: Instant?,
    onSend: (Instant) -> Unit,
) {
    val texts = LocalTexts.current
    val label =
        when {
            time == null -> texts.write("app.visit_choose_time")
            isMove -> texts.write("app.visit_move_to", mapOf("moment" to texts.moment(time)))
            else -> texts.write("app.visit_book_at", mapOf("moment" to texts.moment(time)))
        }

    Problem(work)
    ActionButton(label, { time?.let(onSend) }, Modifier.fillMaxWidth(), enabled = time != null && !work.isBusy)
}
