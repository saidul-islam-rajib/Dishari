package platform.app.replaying

import kotlinx.serialization.Serializable
import kotlinx.serialization.SerializationException
import platform.app.collecting.SentPoint
import platform.app.files.tolerantJson
import platform.app.holemap.Cell
import platform.app.holemap.CellPlace
import platform.app.holemap.DangerType
import platform.app.holemap.MapCopy
import platform.app.holemap.MapIndex
import platform.app.holemap.Place
import platform.app.holemap.SavedMap
import platform.app.riding.Fix
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Instant

class DamagedRide(
    reason: String,
    cause: Throwable? = null,
) : Exception(reason, cause)

@Serializable
data class ReplayMap(
    val index: MapIndex? = null,
    val types: List<DangerType> = emptyList(),
    val cells: List<Cell> = emptyList(),
) {
    fun open() = MapCopy(SavedMap(index = index, types = types), cells.associateBy { it.key })

    companion object {
        fun around(
            points: List<SentPoint>,
            map: MapCopy,
        ): ReplayMap {
            val index = map.saved.index ?: return ReplayMap(types = map.saved.types)
            val keys =
                points
                    .map { CellPlace.of(Place(it.latitude, it.longitude), index.cellDegrees) }
                    .distinct()
                    .flatMap { it.withNeighbours() }
                    .toSet()
            return ReplayMap(index, map.saved.types, map.cells.values.filter { it.key in keys })
        }

        private fun CellPlace.withNeighbours() =
            (row - 1..row + 1).flatMap { row -> (column - 1..column + 1).map { CellPlace(row, it).key } }
    }
}

@Serializable
data class SavedRide(
    val startedAt: Instant,
    val points: List<SentPoint>,
    val settings: Map<String, String> = emptyMap(),
    val muted: Set<String> = emptySet(),
    val map: ReplayMap = ReplayMap(),
) {
    val fixes: List<Fix> get() = points.map(SentPoint::toFix)

    fun check(): SavedRide {
        val times = points.map { it.atMs }
        if (points.size < 2) throw DamagedRide("points")
        if (times.first() < 0 || times.last() > LONGEST_MS) throw DamagedRide("times")
        if (times.zipWithNext().any { (before, after) -> after < before }) throw DamagedRide("order")
        if (fixes.any { !it.isReal || it.accuracyMetres < 0 }) throw DamagedRide("places")
        return this
    }

    fun write(): String = tolerantJson.encodeToString(this)

    companion object {
        private const val LONGEST_MS = 24L * 60 * 60 * 1000

        fun read(text: String): SavedRide =
            try {
                tolerantJson.decodeFromString<SavedRide>(text).check()
            } catch (problem: SerializationException) {
                throw DamagedRide("form", problem)
            }
    }
}

private fun SentPoint.toFix() =
    Fix(
        place = Place(latitude, longitude),
        accuracyMetres = accuracyMetres,
        at = atMs.milliseconds,
        speed = speed,
        direction = direction?.toDouble(),
        isPretended = pretended,
    )
