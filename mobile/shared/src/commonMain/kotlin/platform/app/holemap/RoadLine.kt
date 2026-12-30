package platform.app.holemap

import kotlinx.serialization.Serializable

@Serializable
data class RoadLanes(
    val count: Int,
    val metres: Double,
    val rides: Int,
)

@Serializable
data class RoadShape(
    val id: String,
    val road: Road,
    val height: RoadHeight,
    val points: List<Place>,
    val lanes: RoadLanes? = null,
    val name: String? = null,
)

data class RoadSpot(
    val metresAlong: Double,
    val metresAside: Double,
    val direction: Double,
    val metresRight: Double = 0.0,
)

class RoadLine(
    val shape: RoadShape,
) {
    private class Piece(
        val start: Flat,
        val way: Flat,
        val startsAt: Double,
    ) {
        val length = way.length
        val direction = checkNotNull(way.direction)

        fun nearest(point: Flat): RoadSpot {
            val share = (((point - start) dot way) / (length * length)).coerceIn(0.0, 1.0)
            val aside = point - (start + way * share)
            val metresRight = (aside dot Flat(way.north, -way.east)) / length
            return RoadSpot(startsAt + share * length, aside.length, direction, metresRight)
        }
    }

    private val plane = shape.points.firstOrNull()?.let(::Plane)
    private val pieces: List<Piece> = plane?.let(::cut).orEmpty()

    val start: Place? = shape.points.firstOrNull()
    val end: Place? = shape.points.lastOrNull()
    val length: Double = pieces.lastOrNull()?.let { it.startsAt + it.length } ?: 0.0

    private val reach = start?.let { from -> shape.points.maxOf { from.metresTo(it) } } ?: 0.0

    fun isNear(
        place: Place,
        metres: Double,
    ): Boolean = start?.let { it.metresTo(place) <= reach + metres } ?: false

    fun spots(
        place: Place,
        withinMetres: Double,
    ): List<RoadSpot> {
        val point = plane?.toFlat(place) ?: return emptyList()
        return pieces.map { it.nearest(point) }.filter { it.metresAside <= withinMetres }
    }

    fun nearest(
        place: Place,
        direction: Double? = null,
        withinDegrees: Double = HALF_CIRCLE,
    ): RoadSpot? =
        spots(place, Double.MAX_VALUE)
            .filter { direction == null || angleBetween(direction, it.direction) <= withinDegrees }
            .minByOrNull { it.metresAside }

    private fun cut(plane: Plane): List<Piece> {
        var at = 0.0
        return shape.points
            .map(plane::toFlat)
            .zipWithNext()
            .filter { (from, to) -> from != to }
            .map { (from, to) -> Piece(from, to - from, at).also { at += it.length } }
    }
}
