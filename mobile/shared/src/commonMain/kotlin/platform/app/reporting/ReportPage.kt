package platform.app.reporting

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import platform.app.Device
import platform.app.Parts
import platform.app.agreements.LOCATION
import platform.app.connection.Network
import platform.app.holemap.Place
import platform.app.location.Access
import platform.app.looks.DangerSign
import platform.app.looks.Looks
import platform.app.looks.Symbol
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Tiles
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.looks.parts.Wrong
import platform.app.looks.parts.rounded
import platform.app.maps.MapPlace
import platform.app.maps.MapProblem
import platform.app.maps.MapSetUp
import platform.app.maps.chooseMap
import platform.app.maps.readStart
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import kotlin.time.Clock
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds
import kotlin.uuid.Uuid

private const val CLOSE_ZOOM = 18.0
private const val HAND_METRES = 2.0
private const val MAP_SHAPE = 1.6f
private const val TYPES_AT_FIRST = 6
private const val LONGEST_NOTE = 500
private val LOOK_EVERY = 250.milliseconds
private val FIX_EVERY = 1.seconds

private data class Spot(
    val place: Place,
    val standing: Whereabouts.Standing?,
)

@Composable
fun ReportState(
    device: Device,
    parts: Parts,
    onAccount: () -> Unit,
) {
    val texts = LocalTexts.current
    val box = parts.reports
    val waiting by box.waiting.collectAsState()
    val problems by box.problems.collectAsState()
    val isSaved by box.isSaved.collectAsState()
    val state by box.state.collectAsState()
    val session by parts.session.state.collectAsState()
    val network by device.network.state.collectAsState()
    val preferences by device.preferences.current.collectAsState()
    val reports = waiting.all.size
    val files = waiting.files.size

    if (reports + files + problems.size == 0) return

    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
        when {
            reports > 0 && !session.isSignedIn -> {
                Notice(texts.write("app.reports_need_account", mapOf("count" to reports)))
            }

            reports > 0 -> {
                Notice(state.hold?.explain(texts) ?: texts.write("app.reports_waiting", mapOf("count" to reports)))
            }

            state.needsPerson -> {
                Notice(state.hold?.explain(texts).orEmpty())
                ActionButton(texts.write("app.open_account"), onAccount, kind = ButtonKind.Quiet)
            }

            files > 0 && network == Network.Paid && !preferences.filesOnMobile -> {
                Notice(texts.write("app.files_wait_wifi", mapOf("count" to files)))
                ActionButton(
                    texts.write("app.files_on_mobile"),
                    { device.preferences.change(preferences.copy(filesOnMobile = true)) },
                    kind = ButtonKind.Quiet,
                )
            }

            files > 0 -> {
                Notice(state.hold?.explain(texts) ?: texts.write("app.files_waiting", mapOf("count" to files)))
            }
        }
        if (!isSaved && reports > 0) {
            Wrong(texts.write("app.phone_full"))
        }
        problems.forEach {
            Wrong(it.explain(texts))
        }
    }
}

@Composable
fun ReportPage(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val (whereabouts, waitedEnough) = watchPlace(device, parts, settings)
    var spot by remember { mutableStateOf<Spot?>(null) }
    var shots by rememberSaveable { mutableStateOf(emptyList<String>()) }

    LaunchedEffect(whereabouts, waitedEnough) {
        spot =
            when (whereabouts) {
                is Whereabouts.Standing -> spot?.takeIf { it.standing != null } ?: Spot(whereabouts.place, whereabouts)
                Whereabouts.Moving -> null
                Whereabouts.Unknown -> spot ?: Spot(parts.findStart(settings), null).takeIf { waitedEnough }
            }
    }

    val close = {
        parts.reports.cleanFiles()
        onClose()
    }

    Page(title = texts.write("app.report"), back = Action(texts.write("app.report_cancel"), close)) {
        val found = spot

        if (whereabouts == Whereabouts.Moving) {
            Notice(texts.write("app.report_stop_first"), tone = Tone.Warn, icon = "octagon-minus")
        } else if (found == null) {
            Notice(texts.write("app.report_finding"), icon = "locate-fixed")
        } else {
            key(found) { ReportForm(device, parts, settings, language, found, shots, { shots = it }, onClose) }
        }
    }
}

@Composable
internal fun watchPlace(
    device: Device,
    parts: Parts,
    settings: SettingValues,
): Pair<Whereabouts, Boolean> {
    val given by device.answers.given.collectAsState()
    val access by device.location.state.collectAsState()
    val mayLook = given.isAccepted(LOCATION) && access == Access.Exact
    val watch = remember(settings) { StopWatch(StopRules.from(settings, parts.guide.limits)) }
    var seen by remember { mutableStateOf<Pair<Whereabouts, Boolean>>(Whereabouts.Unknown to !mayLook) }

    LaunchedEffect(watch, mayLook) {
        if (!mayLook) {
            seen = Whereabouts.Unknown to true
            return@LaunchedEffect
        }

        val until = device.elapsed.now() + settings.number("report.wait_seconds").seconds
        launch {
            device.locations.fixes(FIX_EVERY).collect { fix ->
                watch.take(fix)
                parts.trail.take(fix)
            }
        }

        while (true) {
            val now = device.elapsed.now()
            seen = watch.check(now) to (now >= until)
            delay(LOOK_EVERY)
        }
    }
    return seen
}

@Composable
private fun ReportForm(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    spot: Spot,
    shots: List<String>,
    onShots: (List<String>) -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val map by parts.holeMap.copy.collectAsState()
    val types = remember(map.types) { parts.guide.typesOn(map) }
    var type by rememberSaveable { mutableStateOf(types.first().key) }
    var note by rememberSaveable { mutableStateOf("") }
    var chosen by remember { mutableStateOf<Place?>(null) }
    val place = chosen ?: spot.standing?.place

    PlaceMap(device, settings, spot, chosen) { chosen = it }
    TypeChoice(types, type, language) { type = it }
    Shots(device, settings, shots, parts.guide.limits.mostFiles, onChange = onShots)
    Entry(texts.write("app.report_note"), note, isLong = true) { note = it.take(LONGEST_NOTE) }
    ActionButton(
        texts.write("app.report_send"),
        {
            val target = place ?: spot.place
            val passed = parts.trail.nearestTo(target)
            parts.reports.add(
                DangerReport(
                    id = Uuid.random().toString(),
                    type = type,
                    place = target,
                    accuracyMetres = spot.standing?.accuracyMetres.takeIf { chosen == null },
                    phoneMetres = passed?.place?.metresTo(target),
                    pretended = passed?.isPretended ?: false,
                    direction = spot.standing?.direction ?: parts.findDirection(),
                    note = note.trim().ifEmpty { null },
                    seenAt = Clock.System.now(),
                    files = shots,
                ),
            )
            onClose()
        },
        Modifier.fillMaxWidth(),
        enabled = place != null,
    )
}

@Composable
private fun PlaceMap(
    device: Device,
    settings: SettingValues,
    spot: Spot,
    chosen: Place?,
    onChoose: (Place?) -> Unit,
) {
    val texts = LocalTexts.current
    val choice = chooseMap(device, settings)
    val start = MapPlace(spot.place.latitude, spot.place.longitude, CLOSE_ZOOM)
    var seen by remember { mutableStateOf(start) }

    Words(texts.write(if (spot.standing == null) "app.report_choose_place" else "app.report_check_place"))
    MapProblem(choice)
    Box(
        Modifier.fillMaxWidth().aspectRatio(MAP_SHAPE).rounded(),
        contentAlignment = Alignment.Center,
    ) {
        key(choice.adapter) {
            choice.adapter.Show(
                MapSetUp(
                    place = seen,
                    points = emptyList(),
                    showsPerson = spot.standing != null,
                    isDark = Looks.isDark,
                ),
                {
                    seen = it
                    val place = Place(it.latitude, it.longitude)
                    onChoose(place.takeIf { chosen != null || place.metresTo(spot.place) > HAND_METRES })
                },
                Modifier.fillMaxSize().semantics { contentDescription = texts.write("app.map") },
            )
        }
        Symbol(
            "map-pin",
            Modifier.padding(bottom = Looks.spaces.huge),
            color = Looks.colors.info,
            size = Looks.spaces.huge,
        )
    }
}

@Composable
private fun TypeChoice(
    types: List<ReportType>,
    chosen: String,
    language: String,
    onChoose: (String) -> Unit,
) {
    val texts = LocalTexts.current
    var showsAll by rememberSaveable { mutableStateOf(false) }
    val first = types.take(TYPES_AT_FIRST)
    val isShort = !showsAll && types.size > first.size && first.any { it.key == chosen }

    Group(texts.write("app.report_what")) {
        Tiles(
            if (isShort) first else types,
            types.firstOrNull { it.key == chosen },
            { it?.nameIn(language) ?: chosen },
            { DangerSign(it?.key ?: chosen, chosen, Modifier.clearAndSetSemantics {}) },
        ) { it?.let { type -> onChoose(type.key) } }

        if (isShort) {
            ActionButton(
                texts.write("app.show_all", mapOf("count" to types.size)),
                { showsAll = true },
                kind = ButtonKind.Plain,
            )
        }
    }
}

@Composable
internal fun Shots(
    device: Device,
    settings: SettingValues,
    shots: List<String>,
    most: Int,
    folder: ShotFolder = device.shots,
    kinds: Set<ShotKind> = device.camera.kinds,
    onChange: (List<String>) -> Unit,
) {
    val texts = LocalTexts.current
    val scope = rememberCoroutineScope()
    val current by rememberUpdatedState(shots)
    var result by remember { mutableStateOf<ShotResult?>(null) }
    var isBusy by remember { mutableStateOf(false) }

    fun take(kind: ShotKind) {
        scope.launch {
            isBusy = true
            val shot = device.takeShot(kind, settings, folder)
            result = shot.result
            if (shot.result == ShotResult.Taken) onChange(current + shot.name)
            isBusy = false
        }
    }

    shots.forEachIndexed { index, name ->
        ActionButton(
            texts.write("app.report_remove_file", mapOf("number" to index + 1)),
            {
                folder.delete(name)
                onChange(shots - name)
            },
            kind = ButtonKind.Quiet,
            icon = "trash-2",
        )
    }
    if (shots.size < most) {
        kinds.forEach { kind ->
            ActionButton(
                texts.write("app.report_${kind.name.lowercase()}"),
                { take(kind) },
                Modifier.fillMaxWidth(),
                ButtonKind.Quiet,
                kind.icon,
                !isBusy,
            )
        }
    }
    ShotProblem(device, result)
}

@Composable
internal fun ShotProblem(
    device: Device,
    result: ShotResult?,
) {
    val texts = LocalTexts.current

    when (result) {
        ShotResult.NotAllowed -> {
            Notice(texts.write("app.camera_not_allowed"))
            ActionButton(
                texts.write("app.open_phone_settings"),
                device.location::openPhoneSettings,
                kind = ButtonKind.Quiet,
            )
        }

        ShotResult.NotPossible -> {
            Notice(texts.write("app.camera_not_possible"))
        }

        ShotResult.Taken, ShotResult.Cancelled, null -> {}
    }
}

private fun Parts.findStart(settings: SettingValues): Place =
    rides.lastPlace ?: settings.readStart().let { Place(it.latitude, it.longitude) }

private fun Parts.findDirection(): Int? =
    rides.now.value
        ?.moment
        ?.position
        ?.direction
        ?.toWholeDegrees()
