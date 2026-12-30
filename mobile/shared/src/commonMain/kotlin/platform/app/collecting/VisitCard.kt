package platform.app.collecting

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import kotlinx.coroutines.launch
import platform.app.Device
import platform.app.Parts
import platform.app.holemap.Danger
import platform.app.holemap.MapCopy
import platform.app.looks.DangerSign
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Tone
import platform.app.reporting.DangerReport
import platform.app.reporting.HoleVisit
import platform.app.reporting.ShotKind
import platform.app.reporting.ShotProblem
import platform.app.reporting.ShotResult
import platform.app.reporting.VisitResult
import platform.app.reporting.Whereabouts
import platform.app.reporting.takeShot
import platform.app.reporting.watchPlace
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import kotlin.time.Clock
import kotlin.time.Instant
import kotlin.uuid.Uuid

const val VISIT_HOLES = "holes.visit"

fun MapCopy.dangersWithin(
    metres: Double,
    here: Whereabouts.Standing,
    now: Instant,
): List<Danger> =
    activeDangers(now)
        .filter { here.place.metresTo(it.place) <= metres }
        .sortedBy { here.place.metresTo(it.place) }

@Composable
fun VisitCard(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
) {
    val rights by parts.rights.collectAsState()

    if (VISIT_HOLES in rights && ShotKind.Picture in device.camera.kinds) {
        NearDangers(device, parts, settings, language)
    }
}

@Composable
private fun NearDangers(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
) {
    val texts = LocalTexts.current
    val scope = rememberCoroutineScope()
    val map by parts.holeMap.copy.collectAsState()
    val (whereabouts, _) = watchPlace(device, parts, settings)
    var visited by rememberSaveable { mutableStateOf(emptyList<String>()) }
    var isBusy by remember { mutableStateOf(false) }
    var result by remember { mutableStateOf<ShotResult?>(null) }
    val here = whereabouts as? Whereabouts.Standing ?: return
    val metres = settings.number("dangers.visit_metres")
    val near = map.dangersWithin(metres, here, Clock.System.now())
    val open = near.filterNot { it.id in visited }

    fun visit(
        danger: Danger,
        seen: VisitResult,
    ) {
        val report =
            DangerReport(
                id = Uuid.random().toString(),
                type = danger.type,
                place = here.place,
                accuracyMetres = here.accuracyMetres,
                pretended = parts.trail.nearestTo(here.place)?.isPretended ?: false,
                seenAt = Clock.System.now(),
                visit = HoleVisit(danger.id, seen),
            )
        isBusy = true
        scope.launch {
            try {
                val shot = device.takeShot(ShotKind.Picture, settings)
                result = shot.result
                if (shot.result == ShotResult.Taken) {
                    parts.reports.add(report.copy(files = listOf(shot.name)))
                    visited = visited + danger.id
                }
            } finally {
                isBusy = false
            }
        }
    }

    if (near.isEmpty()) return

    if (open.size < near.size) Notice(texts.write("app.visit_kept"), icon = "check")

    if (open.isNotEmpty() && here.accuracyMetres > metres) {
        Notice(texts.write("app.visit_unsure"), tone = Tone.Warn, icon = "locate-fixed")
    } else {
        open.forEach { danger ->
            val name = parts.guide.nameOf(danger.type, map, language)

            Panel(tone = Tone.Sunk) {
                ListRow(
                    texts.write("app.visit_near", mapOf("name" to name)),
                    lead = { DangerSign(danger.type, name, Modifier.clearAndSetSemantics {}) },
                )
                VisitResult.entries.forEach { seen ->
                    ActionButton(
                        texts.write("app.visit_${seen.name.lowercase()}"),
                        { visit(danger, seen) },
                        Modifier.fillMaxWidth(),
                        if (seen == VisitResult.Found) ButtonKind.Main else ButtonKind.Quiet,
                        "camera",
                        !isBusy,
                    )
                }
            }
        }
    }
    ShotProblem(device, result)
}
