package platform.app.collecting

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.launch
import platform.app.Device
import platform.app.Parts
import platform.app.holemap.Danger
import platform.app.holemap.MapCopy
import platform.app.reporting.DangerReport
import platform.app.reporting.HoleVisit
import platform.app.reporting.Notice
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

    Column(
        Modifier.fillMaxWidth().padding(horizontal = 24.dp, vertical = 8.dp),
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        if (open.size < near.size) Notice(texts.write("app.visit_kept"))

        if (open.isNotEmpty() && here.accuracyMetres > metres) {
            Notice(texts.write("app.visit_unsure"))
        } else {
            open.forEach { danger ->
                Text(
                    texts.write("app.visit_near", mapOf("name" to parts.guide.nameOf(danger.type, map, language))),
                    style = MaterialTheme.typography.titleMedium,
                )
                VisitResult.entries.forEach { seen ->
                    OutlinedButton(
                        { visit(danger, seen) },
                        Modifier.fillMaxWidth().heightIn(min = 48.dp),
                        enabled = !isBusy,
                    ) { Text(texts.write("app.visit_${seen.name.lowercase()}")) }
                }
            }
        }
        ShotProblem(device, result)
    }
}
