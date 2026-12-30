package platform.app.emergency

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.io.IOException
import kotlinx.serialization.Serializable
import platform.app.holemap.FULL_CIRCLE
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.settings.SettingValues
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.math.absoluteValue
import kotlin.math.roundToInt
import kotlin.math.roundToLong
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

private const val WINDS = 8
private const val DECIMALS = 5
private const val DECIMAL_STEPS = 100_000

@Serializable
data class Spot(
    val place: Place,
    val accuracyMetres: Double,
    val at: Instant,
    val direction: Double? = null,
) {
    val wind: Int? get() = direction?.let { (it / FULL_CIRCLE * WINDS).roundToInt().mod(WINDS) }

    fun age(now: Instant): Duration = (now - at).coerceAtLeast(Duration.ZERO)
}

data class NearRoad(
    val name: String,
    val isSure: Boolean,
)

data class NearLandmark(
    val name: String,
    val metres: Double,
)

fun Double.toFiveDecimals(): String {
    val steps = (absoluteValue * DECIMAL_STEPS).roundToLong()
    val sign = if (this < 0 && steps > 0) "-" else ""
    return "$sign${steps / DECIMAL_STEPS}.${(steps % DECIMAL_STEPS).toString().padStart(DECIMALS, '0')}"
}

fun MapCopy.nearestRoad(
    spot: Spot,
    settings: SettingValues,
): NearRoad? {
    val within = settings.number("place.road_metres")
    val near =
        linesNear(spot.place, within)
            .mapNotNull { line -> line.nearest(spot.place)?.let { line.shape.name to it.metresAside } }
            .filter { it.second <= within }
            .sortedBy { it.second }
    val name = near.firstNotNullOfOrNull { it.first } ?: return null
    val isSure = near.first().first == name && spot.accuracyMetres <= settings.number("place.sure_metres")
    return NearRoad(name, isSure)
}

fun MapCopy.nearestLandmark(
    spot: Spot,
    settings: SettingValues,
): NearLandmark? =
    landmarks
        .map { NearLandmark(it.name, spot.place.metresTo(it.place)) }
        .filter { it.metres <= settings.number("place.landmark_metres") }
        .minByOrNull { it.metres }

class Whereabouts(
    storage: Storage,
    private val clock: Clock = Clock.System,
) {
    private val saved = Saved(storage, "last-spot", Spot.serializer())
    private val current = MutableStateFlow(saved.read())
    private var savedAt: Instant? = null

    val last: StateFlow<Spot?> = current.asStateFlow()

    fun now(): Instant = clock.now()

    fun take(fix: Fix) {
        if (!fix.isReal || fix.isPretended) return
        val spot = Spot(fix.place, fix.accuracyMetres, now(), fix.direction ?: current.value?.direction)
        current.value = spot

        if (savedAt?.let { spot.at - it >= SAVE_EVERY } != false) {
            savedAt = spot.at

            try {
                saved.write(spot)
            } catch (_: IOException) {
            }
        }
    }

    private companion object {
        val SAVE_EVERY = 30.seconds
    }
}
