package platform.app.riding

import platform.app.holemap.Danger
import platform.app.holemap.Flat
import platform.app.holemap.HALF_CIRCLE
import platform.app.holemap.Place
import platform.app.holemap.Plane
import platform.app.holemap.Road
import platform.app.holemap.RoadHeight
import platform.app.holemap.RoadLine
import platform.app.holemap.RoadSpot
import platform.app.holemap.angleBetween
import platform.app.holemap.radians
import platform.app.settings.SettingValues
import kotlin.math.cos
import kotlin.math.sin
import kotlin.math.tan
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds

data class RoadRules(
    val turnDegrees: Double,
    val besideMetres: Double,
    val besideDegrees: Double,
    val lineMetres: Double,
    val clearMetres: Double,
    val pathLength: Duration,
    val aheadMetres: Double,
    val oppositeIsSilent: Boolean,
) {
    companion object {
        fun from(settings: SettingValues) =
            RoadRules(
                turnDegrees = settings.number("road.turn_degrees"),
                besideMetres = settings.number("road.beside_metres"),
                besideDegrees = settings.number("road.beside_degrees"),
                lineMetres = settings.number("road.line_metres"),
                clearMetres = settings.number("road.clear_metres"),
                pathLength = settings.number("road.path_seconds").seconds,
                aheadMetres = settings.number("road.ahead_metres"),
                oppositeIsSilent = settings.isOn("road.opposite_silent"),
            )
    }
}

data class Ahead(
    val danger: Danger,
    val metres: Double,
    val lineId: String? = null,
)

data class RoadMatch(
    val line: RoadLine,
    val metresAlong: Double,
    val isAgainst: Boolean,
    val metresRight: Double = 0.0,
)

class RoadMatcher(
    private val rules: RoadRules,
    var lines: List<RoadLine> = emptyList(),
) {
    private val path = ArrayDeque<Position>()
    private val refused = mutableSetOf<String>()

    var match: RoadMatch? = null
        private set

    fun take(position: Position) {
        if (position.direction == null) return
        val last = path.lastOrNull()

        if (last == null || position.place.metresTo(last.place) >= SMALLEST_STEP_METRES) {
            path.addLast(position)
            path.removeAll { position.at - it.at > rules.pathLength }
        }

        match = findRoad(position)
    }

    fun forget() {
        path.clear()
        refused.clear()
        match = null
    }

    fun findAhead(
        position: Position,
        dangers: List<Danger>,
    ): List<Ahead> {
        val direction = position.direction ?: return emptyList()
        val plane = Plane(position.place)
        return dangers
            .mapNotNull { danger ->
                plane
                    .toFlat(danger.place)
                    .takeIf { it.length <= rules.aheadMetres }
                    ?.let { findDanger(danger, it, direction) }
            }.filter { it.metres in 0.0..rules.aheadMetres }
            .sortedBy { it.metres }
    }

    private fun findDanger(
        danger: Danger,
        way: Flat,
        direction: Double,
    ): Ahead? {
        val road = match
        val alongRoad = road?.let { findAlong(it, danger) }

        return when {
            alongRoad != null -> alongRoad
            danger.needsLine -> null
            road != null && !road.line.isSameKind(danger) -> null
            else -> metresStraight(danger, way, direction)?.let { Ahead(danger, it) }
        }
    }

    private fun findAlong(
        road: RoadMatch,
        danger: Danger,
    ): Ahead? {
        if (!road.line.isSameKind(danger)) return null
        val passed = mutableSetOf<String>()
        var part: RoadMatch? = road
        var metresBefore = 0.0

        while (part != null && metresBefore <= rules.aheadMetres && passed.add(part.line.shape.id)) {
            metresOn(part, danger)?.let { return Ahead(danger, metresBefore + it, part.line.shape.id) }
            metresBefore += part.metresLeft
            part = findNext(part)
        }
        return null
    }

    private fun metresOn(
        road: RoadMatch,
        danger: Danger,
    ): Double? {
        val sign = if (road.isAgainst) -1 else 1
        return road.line
            .spots(danger.place, rules.lineMetres)
            .filter { spot ->
                danger.warnsTowards(spot.direction)
            }.map { (it.metresAlong - road.metresAlong) * sign }
            .filter { it >= 0 }
            .minOrNull()
    }

    private val RoadMatch.metresLeft get() = if (isAgainst) metresAlong else line.length - metresAlong

    private fun findNext(road: RoadMatch): RoadMatch? {
        val end = (if (road.isAgainst) road.line.start else road.line.end) ?: return null
        val direction = road.line.nearest(end)?.direction ?: return null

        return lines
            .filter {
                it.shape.id != road.line.shape.id && it.shape.road == road.line.shape.road &&
                    it.shape.height == road.line.shape.height
            }.mapNotNull { line ->
                line
                    .nearest(end, direction, rules.turnDegrees)
                    ?.takeIf { it.metresAside <= rules.lineMetres }
                    ?.let { line to it }
            }.filter { (line, spot) -> if (road.isAgainst) spot.metresAlong > 0 else spot.metresAlong < line.length }
            .minByOrNull { it.second.metresAside }
            ?.let { (line, spot) -> RoadMatch(line, spot.metresAlong, road.isAgainst) }
    }

    private fun metresStraight(
        danger: Danger,
        way: Flat,
        direction: Double,
    ): Double? {
        if (!danger.warnsTowards(direction)) return null

        val turned = radians(angleBetween(way.direction ?: direction, direction))
        val ahead = way.length * cos(turned)
        val beside = way.length * sin(turned)
        return ahead.takeIf { it >= 0 && beside <= rules.besideMetres + it * tan(radians(rules.besideDegrees)) }
    }

    private fun Danger.warnsTowards(way: Double): Boolean {
        val isSameWay = direction?.let { angleBetween(it.toDouble(), way) <= rules.turnDegrees } ?: true
        return isSameWay || (!rules.oppositeIsSilent && isOpposite(way, rules.turnDegrees))
    }

    private fun findRoad(position: Position): RoadMatch? {
        val all = lines.mapNotNull { measure(it, position) }.sortedBy { it.metresAside }
        val best = all.firstOrNull()

        if (best != null && best.isNearerThanAll(all.filterNot { it == best })) refused -= best.line.shape.id

        val possible = all.filterNot { it.line.shape.id in refused }
        val chosen = possible.firstOrNull() ?: return null
        if (!chosen.isNearerThanAll(possible - chosen) || chosen.count < KNOWN_AFTER) return null

        refused += (all - chosen).filter { it.count >= KNOWN_AFTER }.map { it.line.shape.id }
        refused.retainAll(all.map { it.line.shape.id }.toSet())
        return RoadMatch(chosen.line, chosen.last.metresAlong, chosen.isAgainst, chosen.last.metresRight)
    }

    private fun Measured.isNearerThanAll(others: List<Measured>) =
        others.all { it.metresAside - metresAside >= rules.clearMetres }

    private class Measured(
        val line: RoadLine,
        val last: RoadSpot,
        val isAgainst: Boolean,
        val metresAside: Double,
        val count: Int,
    )

    private fun measure(
        line: RoadLine,
        position: Position,
    ): Measured? {
        val direction = position.direction ?: return null
        val (last, isAgainst) = spotOn(line, position.place, direction) ?: return null
        val spots = path.mapNotNull { spotOn(line, it.place, it.direction ?: direction)?.first }
        val aside = if (spots.isEmpty()) last.metresAside else spots.map { it.metresAside }.average()
        return Measured(line, last, isAgainst, aside, spots.size)
    }

    private fun spotOn(
        line: RoadLine,
        place: Place,
        direction: Double,
    ): Pair<RoadSpot, Boolean>? =
        line
            .spots(place, rules.lineMetres)
            .filter { it.metresAlong > 0 && it.metresAlong < line.length }
            .mapNotNull { spot ->
                val angle = angleBetween(direction, spot.direction)
                when {
                    angle <= rules.turnDegrees -> spot to false
                    angle >= HALF_CIRCLE - rules.turnDegrees -> spot to true
                    else -> null
                }
            }.minByOrNull { it.first.metresAside }

    private fun RoadLine.isSameKind(danger: Danger) = shape.road == danger.road && shape.height == danger.height

    private val Danger.needsLine: Boolean
        get() = needsRoadMatch || height != RoadHeight.Ground || road == Road.ServiceLane

    private companion object {
        const val SMALLEST_STEP_METRES = 2.0
        const val KNOWN_AFTER = 3
    }
}
