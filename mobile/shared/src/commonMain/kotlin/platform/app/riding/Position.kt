package platform.app.riding

import platform.app.holemap.Place
import kotlin.time.Duration

data class Fix(
    val place: Place,
    val accuracyMetres: Double,
    val at: Duration,
    val speed: Double? = null,
    val speedAccuracy: Double? = null,
    val direction: Double? = null,
    val directionAccuracy: Double? = null,
    val isPretended: Boolean = false,
) {
    val isReal: Boolean
        get() =
            place.latitude in -MAXIMUM_LATITUDE..MAXIMUM_LATITUDE &&
                place.longitude in -MAXIMUM_LONGITUDE..MAXIMUM_LONGITUDE &&
                accuracyMetres.isFinite()

    private companion object {
        const val MAXIMUM_LATITUDE = 90.0
        const val MAXIMUM_LONGITUDE = 180.0
    }
}

data class Position(
    val place: Place,
    val speed: Double,
    val direction: Double?,
    val uncertaintyMetres: Double,
    val isSteady: Boolean,
    val at: Duration,
    val accuracyMetres: Double = uncertaintyMetres,
)
