package platform.app.holemap

import kotlinx.serialization.Serializable
import kotlin.math.PI
import kotlin.math.asin
import kotlin.math.cos
import kotlin.math.pow
import kotlin.math.sin
import kotlin.math.sqrt

@Serializable
data class Place(
    val latitude: Double,
    val longitude: Double,
) {
    fun metresTo(other: Place): Double {
        val latitude = radians(other.latitude - latitude) / 2
        val longitude = radians(other.longitude - longitude) / 2
        val chord =
            sin(latitude).pow(2) +
                cos(radians(this.latitude)) * cos(radians(other.latitude)) * sin(longitude).pow(2)
        return 2 * EARTH_RADIUS_METRES * asin(sqrt(chord))
    }

    companion object {
        const val EARTH_RADIUS_METRES = 6_371_008.8
    }
}

fun radians(degrees: Double): Double = degrees * PI / HALF_CIRCLE

private const val HALF_CIRCLE = 180
