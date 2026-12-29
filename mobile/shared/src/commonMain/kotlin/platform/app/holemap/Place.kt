package platform.app.holemap

import kotlinx.serialization.Serializable
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.hypot
import kotlin.math.pow
import kotlin.math.sin
import kotlin.math.sqrt

const val FULL_CIRCLE = 360.0
const val HALF_CIRCLE = 180.0

@Serializable
data class Place(
    val latitude: Double,
    val longitude: Double,
) {
    fun metresTo(other: Place): Double = Plane(this).toFlat(other).length

    fun directionTo(other: Place): Double? = Plane(this).toFlat(other).direction

    fun moved(
        direction: Double,
        metres: Double,
    ): Place = Plane(this).toPlace(Flat.of(direction, metres))
}

data class Flat(
    val east: Double,
    val north: Double,
) {
    val length: Double get() = hypot(east, north)

    val direction: Double? get() = if (length == 0.0) null else toDirection(degrees(atan2(east, north)))

    operator fun plus(other: Flat) = Flat(east + other.east, north + other.north)

    operator fun minus(other: Flat) = Flat(east - other.east, north - other.north)

    operator fun times(share: Double) = Flat(east * share, north * share)

    infix fun dot(other: Flat): Double = east * other.east + north * other.north

    companion object {
        val Zero = Flat(0.0, 0.0)

        fun of(
            direction: Double,
            metres: Double,
        ) = Flat(sin(radians(direction)) * metres, cos(radians(direction)) * metres)
    }
}

class Plane(
    private val middle: Place,
) {
    private val metresNorth: Double
    private val metresEast: Double

    init {
        val latitude = radians(middle.latitude)
        val curve = 1 - FLATNESS * sin(latitude).pow(2)
        metresNorth = radians(EARTH_RADIUS_METRES * (1 - FLATNESS) / curve.pow(1.5))
        metresEast = radians(EARTH_RADIUS_METRES / sqrt(curve) * cos(latitude))
    }

    fun toFlat(place: Place) =
        Flat(turn(middle.longitude, place.longitude) * metresEast, (place.latitude - middle.latitude) * metresNorth)

    fun toPlace(flat: Flat) =
        Place(middle.latitude + flat.north / metresNorth, middle.longitude + flat.east / metresEast)

    private companion object {
        const val EARTH_RADIUS_METRES = 6_378_137.0
        const val FLATNESS = 0.006_694_379_990_14
    }
}

fun toDirection(degrees: Double): Double = ((degrees % FULL_CIRCLE) + FULL_CIRCLE) % FULL_CIRCLE

fun turn(
    from: Double,
    to: Double,
): Double = toDirection(to - from + HALF_CIRCLE) - HALF_CIRCLE

fun angleBetween(
    one: Double,
    other: Double,
): Double = abs(turn(one, other))

fun radians(degrees: Double): Double = degrees * PI / HALF_CIRCLE

fun degrees(radians: Double): Double = radians * HALF_CIRCLE / PI
