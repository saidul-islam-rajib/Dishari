package platform.app.maps

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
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
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import kotlinx.coroutines.delay
import platform.app.Device
import platform.app.Parts
import platform.app.agreements.LOCATION
import platform.app.files.tolerantJson
import platform.app.holemap.HoleMap
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.location.Access
import platform.app.looks.Looks
import platform.app.looks.parts.Help
import platform.app.looks.parts.Words
import platform.app.looks.parts.Wrong
import platform.app.looks.rememberSigns
import platform.app.riding.RideView
import platform.app.settings.SettingValues
import platform.app.signals.nameIn
import platform.app.texts.LocalTexts
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.minutes

@Composable
fun MapPage(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    modifier: Modifier = Modifier,
) {
    val texts = LocalTexts.current
    val choice = chooseMap(device, settings)
    val adapter = choice.adapter
    var moved by rememberSaveable { mutableStateOf<String?>(null) }
    val given by device.answers.given.collectAsState()
    val access by device.location.state.collectAsState()
    val map by parts.holeMap.copy.collectAsState()
    val ride by parts.rides.now.collectAsState()
    val chosenPlace = moved?.let { tolerantJson.decodeFromString<MapPlace>(it) } ?: settings.readStart()
    val ridePlace = ride?.moment?.position?.place
    val place = ridePlace?.let { chosenPlace.copy(latitude = it.latitude, longitude = it.longitude) } ?: chosenPlace
    val view = ride?.moment?.view ?: RideView()
    val points =
        remember(map, place, language, view) {
            map.pointsNear(
                Place(place.latitude, place.longitude),
                settings.wholeNumber("maps.most_points"),
                language,
                view,
            )
        }

    Box(modifier) {
        key(adapter) {
            adapter.Show(
                MapSetUp(
                    place = place,
                    points = points,
                    showsPerson = given.isAccepted(LOCATION) && access in listOf(Access.Exact, Access.Rough),
                    isDark = Looks.isDark,
                    follows = ridePlace != null,
                    signs = rememberSigns(remember(points) { points.map(MapPoint::type).toSet() }),
                ),
                { moved = tolerantJson.encodeToString(it) },
                Modifier.fillMaxSize().semantics { contentDescription = texts.write("app.map") },
            )
        }
        MapProblem(choice, Modifier.verticalScroll(rememberScrollState()).padding(Looks.spaces.medium))
    }
}

private fun MapCopy.pointsNear(
    middle: Place,
    most: Int,
    language: String,
    view: RideView,
): List<MapPoint> =
    activeDangers(Clock.System.now())
        .filter(view::shows)
        .sortedBy { it.place.metresTo(middle) }
        .take(most)
        .map { MapPoint(it.id, it.latitude, it.longitude, types[it.type]?.nameIn(language) ?: it.type, it.type) }

@Composable
fun MapState(holeMap: HoleMap) {
    val map by holeMap.copy.collectAsState()
    val texts = LocalTexts.current
    val isKept by holeMap.isKept.collectAsState()
    val updatedAt = map.updatedAt ?: return
    val now by produceState(Clock.System.now()) {
        while (true) {
            delay(1.minutes)
            value = Clock.System.now()
        }
    }

    val (key, count) = describeAge(maxOf(now, updatedAt) - updatedAt)
    if (map.dangers.isEmpty()) Words(texts.write("app.no_holes"))
    if (!isKept) Wrong(texts.write("app.map_not_kept"))
    Help(texts.write(key, mapOf("count" to count)))
}

internal fun describeAge(age: Duration): Pair<String, Long> =
    when {
        age < 1.minutes -> "app.updated_now" to 0
        age < 1.hours -> "app.updated_minutes" to age.inWholeMinutes
        age < 1.days -> "app.updated_hours" to age.inWholeHours
        age < 2.days -> "app.updated_day" to 1
        else -> "app.updated_days" to age.inWholeDays
    }
