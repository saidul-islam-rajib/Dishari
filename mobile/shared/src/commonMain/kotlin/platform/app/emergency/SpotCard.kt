package platform.app.emergency

import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.semantics
import kotlinx.coroutines.delay
import platform.app.Device
import platform.app.Parts
import platform.app.holemap.MapCopy
import platform.app.looks.parts.Help
import platform.app.looks.parts.Notice
import platform.app.looks.parts.PageTitle
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import kotlin.math.roundToInt
import kotlin.time.Duration
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

private val COUNT_EVERY = 5.seconds
private const val LONGEST_WORDS = 300
private const val METRE_STEP = 10

@Composable
fun SpotCard(
    device: Device,
    parts: Parts,
    settings: SettingValues,
) {
    val texts = LocalTexts.current
    val map by parts.holeMap.copy.collectAsState()
    val spot by parts.whereabouts.last.collectAsState()
    val now by produceState(parts.whereabouts.now(), spot) {
        while (true) {
            value = parts.whereabouts.now()
            delay(COUNT_EVERY)
        }
    }

    LaunchedEffect(device) {
        if (device.isLocated()) {
            device.locations
                .fixes(settings.number("position.every_seconds").seconds)
                .collect(parts.whereabouts::take)
        }
    }

    val known = spot

    if (known == null) {
        Notice(texts.write("app.place_unknown"), tone = Tone.Warn, icon = "map-pin")
        return
    }

    Panel(Modifier.semantics(mergeDescendants = true) {}) {
        Help(texts.write("app.place_read_out"))
        texts.nameNear(known, map, settings).forEach { PageTitle(it) }
        Words(
            texts.write(
                "app.place_numbers",
                mapOf(
                    "latitude" to known.place.latitude.toFiveDecimals(),
                    "longitude" to known.place.longitude.toFiveDecimals(),
                ),
            ),
        )
        texts.nameWind(known)?.let { Words(it) }
        Help(texts.write("app.place_accuracy", mapOf("metres" to known.accuracyMetres.toTens())))
        Help(texts.writeAge(known.age(now)))
    }
}

private fun Texts.nameNear(
    spot: Spot,
    map: MapCopy,
    settings: SettingValues,
): List<String> =
    listOfNotNull(
        map.nearestRoad(spot, settings)?.let {
            write(if (it.isSure) "app.place_road" else "app.place_near_road", mapOf("road" to it.name))
        },
        map.nearestLandmark(spot, settings)?.let {
            write("app.place_landmark", mapOf("landmark" to it.name, "metres" to it.metres.toTens()))
        },
    )

private fun Texts.nameWind(spot: Spot): String? =
    spot.wind?.let { write("app.place_direction", mapOf("direction" to write("app.wind.$it"))) }

fun Whereabouts.describe(
    texts: Texts,
    map: MapCopy,
    settings: SettingValues,
): AlertPlace? = last.value?.let { texts.describe(it, map, settings) }

fun Texts.describe(
    spot: Spot,
    map: MapCopy,
    settings: SettingValues,
): AlertPlace =
    AlertPlace(
        spot.place.latitude,
        spot.place.longitude,
        spot.accuracyMetres,
        spot.at,
        spot.direction,
        (nameNear(spot, map, settings) + listOfNotNull(nameWind(spot)))
            .joinToString(". ")
            .take(LONGEST_WORDS)
            .ifEmpty { null },
    )

private fun Double.toTens(): Int = ((this / METRE_STEP).roundToInt() * METRE_STEP).coerceAtLeast(METRE_STEP)

private fun Texts.writeAge(age: Duration): String =
    when {
        age < 1.minutes -> write("app.place_now")
        age < 1.hours -> write("app.place_minutes", mapOf("minutes" to age.inWholeMinutes))
        else -> write("app.place_hours", mapOf("hours" to age.inWholeHours))
    }
