package platform.app.holemap

import kotlinx.serialization.Serializable
import kotlin.math.floor
import kotlin.math.pow
import kotlin.math.round
import kotlin.time.Instant

@Serializable
data class CellVersion(
    val key: String,
    val version: String,
)

@Serializable
data class Landmark(
    val id: String,
    val name: String,
    val latitude: Double,
    val longitude: Double,
) {
    val place: Place get() = Place(latitude, longitude)
}

@Serializable
data class Cell(
    val key: String,
    val version: String,
    val dangers: List<Danger>,
    val roads: List<RoadShape> = emptyList(),
    val landmarks: List<Landmark> = emptyList(),
)

@Serializable
data class MapIndex(
    val cellDegrees: Double,
    val area: List<Place>,
    val types: String,
    val conditions: List<CityCondition>,
    val cells: List<CellVersion>,
)

@Serializable
data class SavedMap(
    val tag: String? = null,
    val index: MapIndex? = null,
    val typesVersion: String? = null,
    val types: List<DangerType> = emptyList(),
    val cells: Map<String, String> = emptyMap(),
    val waiting: Map<String, String> = emptyMap(),
    val updatedAt: Instant? = null,
)

enum class Coverage { Saved, NotSaved, OutsideArea }

data class CellPlace(
    val row: Int,
    val column: Int,
) {
    val key: String get() = "${row}_$column"

    fun middle(cellDegrees: Double) = Place((row + HALF) * cellDegrees, (column + HALF) * cellDegrees)

    companion object {
        private const val HALF = 0.5
        private const val KEPT_DECIMALS = 6

        fun of(
            place: Place,
            cellDegrees: Double,
        ) = CellPlace(indexOf(place.latitude, cellDegrees), indexOf(place.longitude, cellDegrees))

        fun read(key: String): CellPlace? {
            val parts = key.split('_').map { it.toIntOrNull() ?: return null }
            return if (parts.size == 2) CellPlace(parts[0], parts[1]) else null
        }

        private fun indexOf(
            degrees: Double,
            cellDegrees: Double,
        ): Int {
            val scale = 10.0.pow(KEPT_DECIMALS)
            return floor(round(degrees / cellDegrees * scale) / scale).toInt()
        }
    }
}

class MapCopy(
    val saved: SavedMap = SavedMap(),
    val cells: Map<String, Cell> = emptyMap(),
) {
    val types: Map<String, DangerType> = saved.types.associateBy { it.key }

    val dangers: List<Danger> =
        cells.values
            .flatMap { it.dangers }
            .distinctBy { it.id }
            .filter { types[it.type]?.on == true }

    private val lines: List<RoadLine> =
        cells.values
            .flatMap { it.roads }
            .distinctBy { it.id }
            .map(::RoadLine)

    val landmarks: List<Landmark> = cells.values.flatMap { it.landmarks }

    val updatedAt: Instant? get() = saved.updatedAt

    fun linesNear(
        place: Place,
        metres: Double,
    ): List<RoadLine> = lines.filter { it.isNear(place, metres) }

    fun activeDangers(now: Instant): List<Danger> = dangers.filter { it.endsAt == null || it.endsAt > now }

    fun activeConditions(now: Instant): Set<String> =
        saved.index
            ?.conditions
            .orEmpty()
            .filter { it.endsAt > now }
            .map { it.key }
            .toSet()

    fun coverageAt(place: Place): Coverage {
        val index = saved.index ?: return Coverage.NotSaved
        val key = CellPlace.of(place, index.cellDegrees).key

        return when {
            !index.area.surrounds(place) -> Coverage.OutsideArea
            types.isEmpty() || (key !in cells && index.cells.any { it.key == key }) -> Coverage.NotSaved
            else -> Coverage.Saved
        }
    }
}

fun List<Place>.surrounds(place: Place): Boolean {
    var isInside = false
    forEachIndexed { at, corner ->
        val before = this[(at + size - 1) % size]
        val isCrossed = (corner.latitude > place.latitude) != (before.latitude > place.latitude)

        if (isCrossed) {
            val share = (place.latitude - corner.latitude) / (before.latitude - corner.latitude)
            val crossing = corner.longitude + share * (before.longitude - corner.longitude)
            if (place.longitude < crossing) isInside = !isInside
        }
    }
    return isInside
}
