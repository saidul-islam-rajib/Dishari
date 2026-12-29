package platform.app

import platform.app.holemap.Cell
import platform.app.holemap.CityCondition
import platform.app.holemap.Danger
import platform.app.holemap.MapCopy
import platform.app.holemap.MapIndex
import platform.app.holemap.Place
import platform.app.holemap.Road
import platform.app.holemap.RoadHeight
import platform.app.holemap.RoadShape
import platform.app.holemap.SavedMap
import platform.app.holemap.angleBetween
import platform.app.holemap.toDirection
import platform.app.riding.Fix
import platform.app.riding.Ride
import platform.app.riding.RideRules
import platform.app.riding.Warning
import platform.app.riding.WarningKind
import kotlin.math.sqrt
import kotlin.random.Random
import kotlin.time.Duration
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Instant

class RoadPiece(
    val start: Place,
    val direction: Double,
    val length: Double,
    val startsAt: Double,
) {
    val end get() = start.moved(direction, length)
}

class InventedRoad(
    start: Place,
    pieces: List<Pair<Double, Double>>,
) {
    val pieces: List<RoadPiece> =
        buildList {
            pieces.forEach { (direction, length) ->
                val last = lastOrNull()
                add(RoadPiece(last?.end ?: start, direction, length, last?.let { it.startsAt + it.length } ?: 0.0))
            }
        }

    val length = this.pieces.last().let { it.startsAt + it.length }

    fun pieceAt(metres: Double) = pieces.last { it.startsAt <= metres }

    fun placeAt(metres: Double) = pieceAt(metres).let { it.start.moved(it.direction, metres - it.startsAt) }

    fun directionAt(metres: Double) = pieceAt(metres).direction
}

class Sky(
    val errorMetres: Double = 5.0,
    val lostShare: Double = 0.02,
    val jumpShare: Double = 0.002,
    val directionError: Double = 4.0,
    val directionAccuracy: Double? = null,
)

class HeardWarning(
    val warning: Warning,
    val metres: Double,
)

class ReplayResult(
    val road: InventedRoad,
    private val expected: Map<String, Double>,
    val heard: List<HeardWarning>,
) {
    private val leads =
        expected.mapValues { (id, at) ->
            heard
                .firstOrNull { id in it.warning.dangers && it.metres <= at }
                ?.takeIf { it.warning.kind != WarningKind.Late }
                ?.let { at - it.metres }
        }
    private val hundreds = road.length / 100_000

    val missed: List<String> = leads.filterValues { it == null }.keys.toList()

    val wrong: List<HeardWarning> =
        heard.filter { said -> said.warning.dangers.none { id -> expected[id]?.let { said.metres <= it } == true } }

    val repeated: Int =
        heard
            .flatMap { said -> said.warning.dangers.map { it to said.metres } }
            .groupBy({ it.first }, { it.second })
            .values
            .sumOf { places -> places.zipWithNext().count { (first, next) -> next - first < SAME_VISIT_METRES } }

    val missedPerHundred get() = missed.size / hundreds

    val wrongPerHundred get() = wrong.size / hundreds

    val shareOfMissed get() = missed.size.toDouble() / expected.size

    val shortest: List<Pair<String, Double?>> = leads.toList().sortedBy { it.second ?: 0.0 }.take(15)

    fun leadOf(id: String) = leads[id]

    fun shareWithLead(metres: Double) =
        leads
            .count { (id, lead) ->
                lead != null && lead >= minOf(metres, sinceTurn(expected.getValue(id)))
            }.toDouble() /
            expected.size

    private fun sinceTurn(at: Double): Double {
        val turn =
            road.pieces
                .zipWithNext()
                .filter { (from, to) ->
                    to.startsAt <= at && angleBetween(from.direction, to.direction) > SHARP_DEGREES
                }.lastOrNull()
                ?.second
                ?.startsAt ?: 0.0
        return at - turn - SEEN_AFTER_METRES
    }

    private companion object {
        const val SHARP_DEGREES = 45.0
        const val SEEN_AFTER_METRES = 60.0
        const val SAME_VISIT_METRES = 1000.0
    }
}

class Replay(
    private val road: InventedRoad,
    private val rules: RideRules,
    private val seed: Int = 1,
    private val sky: (Double) -> Sky = { Sky() },
    private val rightAt: (Double) -> Double = { 0.0 },
    private val speedAt: (Double) -> Double = { 40 / 3.6 },
) {
    fun run(
        map: MapCopy,
        expected: Map<String, Double>,
        startsAt: Instant = noon,
    ): ReplayResult {
        val random = Random(seed)
        val ride = Ride(rules)
        val heard = mutableListOf<HeardWarning>()
        var metres = 0.0
        var at = Duration.ZERO
        var east = 0.0
        var north = 0.0

        while (metres < road.length) {
            val speed = speedAt(metres)

            if (at.inWholeMilliseconds % 1000 == 0L) {
                val here = sky(metres)
                east = east * KEPT_ERROR + random.nextError(here.errorMetres) * NEW_ERROR
                north = north * KEPT_ERROR + random.nextError(here.errorMetres) * NEW_ERROR
                val jump = if (random.nextDouble() < here.jumpShare) 90.0 else 0.0

                if (random.nextDouble() >= here.lostShare) {
                    ride.take(
                        Fix(
                            place =
                                road
                                    .placeAt(metres)
                                    .moved(road.directionAt(metres) + 90, rightAt(metres))
                                    .moved(90.0, east + jump)
                                    .moved(0.0, north),
                            accuracyMetres = here.errorMetres,
                            at = at,
                            speedAccuracy = here.directionAccuracy?.let { 0.4 },
                            speed = (speed + random.nextError(0.4)).coerceAtLeast(0.0),
                            directionAccuracy = here.directionAccuracy,
                            direction = toDirection(road.directionAt(metres) + random.nextError(here.directionError)),
                        ),
                    )
                }
            }

            ride.check(at, startsAt + at, map).warning?.let { heard += HeardWarning(it, metres) }
            metres += speed * STEP.inWholeMilliseconds / 1000.0
            at += STEP
        }
        return ReplayResult(road, expected, heard)
    }

    companion object {
        val noon = Instant.parse("2026-12-21T06:00:00Z")
        val midnight = Instant.parse("2026-12-21T14:00:00Z")
        private val STEP = 250.milliseconds
        private const val KEPT_ERROR = 0.9
        private val NEW_ERROR = sqrt(1 - KEPT_ERROR * KEPT_ERROR)
    }
}

fun mapWith(
    dangers: List<Danger>,
    condition: String? = null,
    roads: List<RoadShape> = emptyList(),
) = MapCopy(
    SavedMap(
        index =
            MapIndex(
                0.02,
                listOf(Place(20.0, 85.0), Place(27.0, 85.0), Place(27.0, 95.0), Place(20.0, 95.0)),
                "1",
                listOfNotNull(condition).map { CityCondition(it, Replay.noon + 10.days) },
                emptyList(),
            ),
        types = sampleTypes.values.toList(),
    ),
    mapOf("all" to Cell("all", "1", dangers, roads)),
)

class InventedCity(
    seed: Int,
    kilometres: Int,
    private val pastCrossingMetres: Double = 300.0,
) {
    private val random = Random(seed)

    val road =
        InventedRoad(
            Place(23.8, 90.4),
            buildList {
                var direction = 0.0
                repeat(kilometres) {
                    add(direction to 500.0)
                    direction = toDirection(direction + random.nextInt(-20, 21))
                    add(direction to 500.0)
                    direction = toDirection(direction + listOf(-90, 90, 0, 0).random(random))
                }
            },
        )

    private fun hole(
        id: String,
        metres: Double,
        turned: Double = 0.0,
        aside: Double = 0.0,
        kind: Road = Road.Main,
        height: RoadHeight = RoadHeight.Ground,
        needsMatch: Boolean = false,
    ): Danger {
        val direction = road.directionAt(metres)
        val place =
            road
                .placeAt(metres)
                .moved(direction + 90, aside + random.nextError(2.0))
                .moved(direction, random.nextError(3.0))
        return Danger(
            id,
            "pothole",
            place.latitude,
            place.longitude,
            toDirection(direction + turned).toInt(),
            road = kind,
            height = height,
            needsRoadMatch = needsMatch,
        )
    }

    private val starts = (0 until kilometres).map { it * 1000.0 }

    val expected = starts.associate { "own $it" to it + random.nextInt(230, 480) }

    val dangers =
        expected.map { (id, at) -> hole(id, at) } +
            starts.flatMap {
                val old = road.pieceAt(it + 500)
                val past = old.end.moved(old.direction, pastCrossingMetres)
                val isTurn = angleBetween(old.direction, road.directionAt(minOf(it + 1000, road.length))) > 45
                listOfNotNull(
                    hole("opposite $it", it + random.nextInt(500, 900), turned = 180.0, aside = 10.0),
                    hole("lane $it", it + random.nextInt(500, 900), aside = 14.0, kind = Road.ServiceLane),
                    hole("above $it", it + random.nextInt(500, 900), height = RoadHeight.Raised, needsMatch = true),
                    Danger(
                        "old road $it",
                        "pothole",
                        past.latitude,
                        past.longitude,
                        old.direction.toInt(),
                    ).takeIf { isTurn },
                )
            }

    val speedAt: (Double) -> Double = { metres ->
        if (metres % 1000 > 970 ||
            metres % 1000 < 20
        ) {
            15 / 3.6
        } else {
            40 / 3.6
        }
    }
}
