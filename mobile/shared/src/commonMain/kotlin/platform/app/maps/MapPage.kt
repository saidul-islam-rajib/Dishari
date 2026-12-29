package platform.app.maps

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.delay
import platform.app.Device
import platform.app.Parts
import platform.app.agreements.LOCATION
import platform.app.files.tolerantJson
import platform.app.holemap.HoleMap
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.location.Access
import platform.app.settings.SettingValues
import platform.app.signals.nameIn
import platform.app.texts.LocalTexts
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.minutes

private const val DARK_BELOW = 0.5f

@Composable
fun MapPage(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
) {
    val texts = LocalTexts.current
    val name = settings.text("maps.provider")
    var tries by rememberSaveable { mutableStateOf(0) }
    val chosen = device.maps[name]
    val problem = remember(name, tries) { if (chosen == null) "app.map_unknown" else chosen.findProblem() }
    val adapter = if (chosen == null || problem != null) TestMap else chosen
    var moved by rememberSaveable { mutableStateOf<String?>(null) }
    val given by device.answers.given.collectAsState()
    val access by device.location.state.collectAsState()
    val map by parts.holeMap.copy.collectAsState()
    val ride by parts.rides.now.collectAsState()
    val chosenPlace = moved?.let { tolerantJson.decodeFromString<MapPlace>(it) } ?: settings.readStart()
    val ridePlace = ride?.moment?.position?.place
    val place = ridePlace?.let { chosenPlace.copy(latitude = it.latitude, longitude = it.longitude) } ?: chosenPlace
    val points =
        remember(map, place, language) {
            map.pointsNear(Place(place.latitude, place.longitude), settings.wholeNumber("maps.most_points"), language)
        }

    Column(Modifier.fillMaxSize()) {
        if (problem != null) {
            Column(Modifier.padding(horizontal = 24.dp, vertical = 8.dp)) {
                Text(texts.write(problem), Modifier.semantics { liveRegion = LiveRegionMode.Polite })
                OutlinedButton({ tries++ }) { Text(texts.write("app.try_again")) }
            }
        }

        MapState(parts.holeMap, map)

        key(adapter) {
            adapter.Show(
                MapSetUp(
                    place = place,
                    points = points,
                    showsPerson = given.isAccepted(LOCATION) && access in listOf(Access.Exact, Access.Rough),
                    isDark = MaterialTheme.colorScheme.background.luminance() < DARK_BELOW,
                    follows = ridePlace != null,
                ),
                { moved = tolerantJson.encodeToString(it) },
                Modifier.weight(1f).semantics { contentDescription = texts.write("app.map") },
            )
        }
    }
}

private fun MapCopy.pointsNear(
    middle: Place,
    most: Int,
    language: String,
): List<MapPoint> =
    activeDangers(Clock.System.now())
        .sortedBy { it.place.metresTo(middle) }
        .take(most)
        .map { MapPoint(it.id, it.latitude, it.longitude, types[it.type]?.nameIn(language) ?: it.type) }

@Composable
private fun MapState(
    holeMap: HoleMap,
    map: MapCopy,
) {
    val texts = LocalTexts.current
    val isKept by holeMap.isKept.collectAsState()
    val updatedAt = map.updatedAt ?: return
    val now by produceState(Clock.System.now()) {
        while (true) {
            delay(1.minutes)
            value = Clock.System.now()
        }
    }

    Column(Modifier.padding(horizontal = 24.dp)) {
        val (key, count) = describeAge(maxOf(now, updatedAt) - updatedAt)
        Text(texts.write(key, mapOf("count" to count)), style = MaterialTheme.typography.bodySmall)
        if (map.dangers.isEmpty()) Text(texts.write("app.no_holes"))
        if (!isKept) Text(texts.write("app.map_not_kept"))
    }
}

internal fun describeAge(age: Duration): Pair<String, Long> =
    when {
        age < 1.minutes -> "app.updated_now" to 0
        age < 1.hours -> "app.updated_minutes" to age.inWholeMinutes
        age < 1.days -> "app.updated_hours" to age.inWholeHours
        age < 2.days -> "app.updated_day" to 1
        else -> "app.updated_days" to age.inWholeDays
    }

private fun SettingValues.readStart() =
    MapPlace(number("maps.start_latitude"), number("maps.start_longitude"), number("maps.start_zoom"))
