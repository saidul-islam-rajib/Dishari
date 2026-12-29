package platform.app.reporting

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ExtendedFloatingActionButton
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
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
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import org.jetbrains.compose.resources.painterResource
import platform.app.Device
import platform.app.Parts
import platform.app.agreements.LOCATION
import platform.app.connection.Network
import platform.app.holemap.Place
import platform.app.location.Access
import platform.app.maps.MapPlace
import platform.app.maps.MapProblem
import platform.app.maps.MapSetUp
import platform.app.maps.chooseMap
import platform.app.maps.readStart
import platform.app.resources.Res
import platform.app.resources.map_pin
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import kotlin.time.Clock
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds
import kotlin.uuid.Uuid

private const val DARK_BELOW = 0.5f
private const val CLOSE_ZOOM = 18.0
private const val HAND_METRES = 2.0
private const val LONGEST_NOTE = 500
private val LOOK_EVERY = 250.milliseconds
private val FIX_EVERY = 1.seconds

private data class Spot(
    val place: Place,
    val standing: Whereabouts.Standing?,
)

@Composable
fun ReportButton(onOpen: () -> Unit) =
    ExtendedFloatingActionButton(onOpen, Modifier.heightIn(min = 64.dp)) {
        Text(LocalTexts.current.write("app.report"), style = MaterialTheme.typography.titleLarge)
    }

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

    Column(Modifier.fillMaxWidth().padding(horizontal = 24.dp, vertical = 8.dp)) {
        when {
            reports > 0 && !session.isSignedIn -> {
                Notice(texts.write("app.reports_need_account", mapOf("count" to reports)))
            }

            reports > 0 -> {
                Notice(state.hold?.explain(texts) ?: texts.write("app.reports_waiting", mapOf("count" to reports)))
            }

            state.needsPerson -> {
                Notice(state.hold?.explain(texts).orEmpty())
                TextButton(onAccount) { Text(texts.write("app.open_account")) }
            }

            files > 0 && network == Network.Paid && !preferences.filesOnMobile -> {
                Notice(texts.write("app.files_wait_wifi", mapOf("count" to files)))
                TextButton({ device.preferences.change(preferences.copy(filesOnMobile = true)) }) {
                    Text(texts.write("app.files_on_mobile"))
                }
            }

            files > 0 -> {
                Notice(state.hold?.explain(texts) ?: texts.write("app.files_waiting", mapOf("count" to files)))
            }
        }
        if (!isSaved && reports > 0) {
            Text(texts.write("app.phone_full"), color = MaterialTheme.colorScheme.error)
        }
        problems.forEach {
            Text(it.explain(texts), color = MaterialTheme.colorScheme.error)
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

    Column(
        Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(24.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        Text(
            texts.write("app.report"),
            Modifier.semantics { heading() },
            style = MaterialTheme.typography.headlineMedium,
        )
        val found = spot

        if (whereabouts == Whereabouts.Moving) {
            Notice(texts.write("app.report_stop_first"))
        } else if (found == null) {
            Notice(texts.write("app.report_finding"))
        } else {
            key(found) { ReportForm(device, parts, settings, language, found, shots, { shots = it }, onClose) }
        }
        TextButton(
            {
                parts.reports.cleanFiles()
                onClose()
            },
            Modifier.fillMaxWidth(),
        ) { Text(texts.write("app.report_cancel")) }
    }
}

@Composable
private fun watchPlace(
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
    Shots(device, parts, settings, shots, onShots)
    OutlinedTextField(
        note,
        { note = it.take(LONGEST_NOTE) },
        Modifier.fillMaxWidth(),
        label = { Text(texts.write("app.report_note")) },
    )
    Button(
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
        Modifier.fillMaxWidth().heightIn(min = 64.dp),
        enabled = place != null,
    ) { Text(texts.write("app.report_send"), style = MaterialTheme.typography.titleLarge) }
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

    Text(texts.write(if (spot.standing == null) "app.report_choose_place" else "app.report_check_place"))
    MapProblem(choice)
    Box(Modifier.fillMaxWidth().height(220.dp), contentAlignment = Alignment.Center) {
        key(choice.adapter) {
            choice.adapter.Show(
                MapSetUp(
                    place = seen,
                    points = emptyList(),
                    showsPerson = spot.standing != null,
                    isDark = MaterialTheme.colorScheme.background.luminance() < DARK_BELOW,
                ),
                {
                    seen = it
                    val place = Place(it.latitude, it.longitude)
                    onChoose(place.takeIf { chosen != null || place.metresTo(spot.place) > HAND_METRES })
                },
                Modifier.fillMaxSize().semantics { contentDescription = texts.write("app.map") },
            )
        }
        Icon(
            painterResource(Res.drawable.map_pin),
            contentDescription = null,
            Modifier.size(48.dp).padding(bottom = 24.dp),
            tint = MaterialTheme.colorScheme.error,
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
    var isOpen by remember { mutableStateOf(false) }
    val name = types.firstOrNull { it.key == chosen }?.nameIn(language) ?: chosen

    if (!isOpen) {
        OutlinedButton({ isOpen = true }, Modifier.fillMaxWidth().heightIn(min = 48.dp)) {
            Text(texts.write("app.report_type", mapOf("name" to name)))
        }
        return
    }

    Column(Modifier.fillMaxWidth()) {
        types.forEach {
            TextButton(
                {
                    onChoose(it.key)
                    isOpen = false
                },
                Modifier.fillMaxWidth().heightIn(min = 48.dp),
            ) { Text(it.nameIn(language)) }
        }
    }
}

@Composable
private fun Shots(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    shots: List<String>,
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
            val name = device.shots.reserve(kind)
            val longest = settings.number("report.clip_seconds").seconds
            val taken = device.camera.take(kind, device.shots.find(name), longest)
            result = if (taken == ShotResult.Taken && !device.shots.has(name)) ShotResult.NotPossible else taken
            if (result == ShotResult.Taken) onChange(current + name) else device.shots.delete(name)
            isBusy = false
        }
    }

    shots.forEachIndexed { index, name ->
        TextButton({
            device.shots.delete(name)
            onChange(shots - name)
        }) { Text(texts.write("app.report_remove_file", mapOf("number" to index + 1))) }
    }
    if (shots.size < parts.guide.limits.mostFiles) {
        device.camera.kinds.forEach { kind ->
            OutlinedButton({ take(kind) }, Modifier.fillMaxWidth().heightIn(min = 48.dp), enabled = !isBusy) {
                Text(texts.write("app.report_${kind.name.lowercase()}"))
            }
        }
    }
    when (result) {
        ShotResult.NotAllowed -> {
            Notice(texts.write("app.camera_not_allowed"))
            TextButton(device.location::openPhoneSettings) { Text(texts.write("app.open_phone_settings")) }
        }

        ShotResult.NotPossible -> {
            Notice(texts.write("app.camera_not_possible"))
        }

        ShotResult.Taken, ShotResult.Cancelled, null -> {}
    }
}

@Composable
private fun Notice(text: String) = Text(text, Modifier.semantics { liveRegion = LiveRegionMode.Polite })

private fun Parts.findStart(settings: SettingValues): Place =
    rides.lastPlace ?: settings.readStart().let { Place(it.latitude, it.longitude) }

private fun Parts.findDirection(): Int? =
    rides.now.value
        ?.moment
        ?.position
        ?.direction
        ?.toWholeDegrees()
