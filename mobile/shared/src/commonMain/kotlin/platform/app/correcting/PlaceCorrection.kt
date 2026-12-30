package platform.app.correcting

import kotlinx.serialization.Serializable
import platform.app.account.Session
import platform.app.connection.json
import platform.app.holemap.Danger
import platform.app.holemap.LIVE
import platform.app.holemap.Landmark
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import kotlin.time.Instant

@Serializable
enum class CorrectedThing { Danger, Landmark, NewLandmark }

@Serializable
data class PlaceCorrection(
    val id: String,
    val thing: CorrectedThing,
    val latitude: Double,
    val longitude: Double,
    val subjectId: String? = null,
    val name: String? = null,
    val otherSide: Boolean = false,
    val note: String? = null,
)

sealed interface Correctable {
    val place: Place

    data class OfDanger(
        val danger: Danger,
    ) : Correctable {
        override val place get() = danger.place
    }

    data class OfLandmark(
        val landmark: Landmark,
    ) : Correctable {
        override val place get() = landmark.place
    }

    data class Missing(
        override val place: Place,
    ) : Correctable
}

fun MapCopy.correctableNear(
    place: Place,
    metres: Double,
    now: Instant,
): List<Pair<Correctable, Double>> =
    (activeDangers(now).map(Correctable::OfDanger) + landmarks.map(Correctable::OfLandmark))
        .map { it to place.metresTo(it.place) }
        .filter { it.second <= metres }
        .sortedBy { it.second }

suspend fun Session.sendCorrection(correction: PlaceCorrection) {
    send("corrections", LIVE) { json(correction) }
}
