package platform.app.riding

import platform.app.holemap.Coverage
import platform.app.holemap.MapCopy
import platform.app.settings.SettingValues
import kotlin.time.Duration
import kotlin.time.Instant

data class RideRules(
    val position: PositionRules,
    val road: RoadRules,
    val distance: DistanceRules,
    val lane: LaneRules,
    val choice: ChoiceRules,
    val news: NewsRules,
) {
    companion object {
        fun from(settings: SettingValues) =
            RideRules(
                position = PositionRules.from(settings),
                road = RoadRules.from(settings),
                distance = DistanceRules.from(settings),
                lane = LaneRules.from(settings),
                choice = ChoiceRules.from(settings),
                news = NewsRules.from(settings),
            )
    }
}

data class RideMoment(
    val position: Position?,
    val warning: Warning? = null,
    val coverage: Coverage = Coverage.Saved,
    val view: RideView = RideView(),
    val ahead: Map<String, Double> = emptyMap(),
) {
    val state: RideState
        get() =
            when {
                position?.isSteady != true -> RideState.Paused
                coverage != Coverage.Saved -> RideState.NoMap
                else -> RideState.Warning
            }
}

class Ride(
    val rules: RideRules,
) {
    private val filter = PositionFilter(rules.position)
    private val roads = RoadMatcher(rules.road)
    private val lanes = LaneFinder(rules.lane)
    private val distance = WarningDistance(rules.distance)
    private val choice = WarningChoice(rules.choice)

    fun take(fix: Fix) = filter.take(fix)

    fun check(
        at: Duration,
        now: Instant,
        map: MapCopy,
        muted: Set<String> = emptySet(),
    ): RideMoment {
        val position = filter.positionAt(at)
        if (position == null) return RideMoment(null)
        if (!position.isSteady) return RideMoment(position, view = viewOf(position, emptyList()))

        roads.lines = map.linesNear(position.place, rules.road.aheadMetres)
        roads.take(position)
        val chances = lanes.find(roads.match, position)
        val (hidden, ahead) =
            roads
                .findAhead(
                    position,
                    map.activeDangers(now),
                ).partition { lanes.isInOtherLane(it, roads.match, chances) }
        val wanted = distance.metresFor(position, map.activeConditions(now), now)
        val warning = choice.choose(position, ahead, wanted, map.types, muted)
        return RideMoment(
            position,
            warning,
            map.coverageAt(position.place),
            viewOf(position, hidden),
            ahead.associate {
                it.danger.id to
                    it.metres
            },
        )
    }

    private fun viewOf(
        position: Position,
        hidden: List<Ahead>,
    ) = RideView(
        position.direction,
        rules.road.turnDegrees,
        rules.road.oppositeIsSilent && roads.match?.isAgainst != true,
        idsOf(hidden),
    )

    private fun idsOf(found: List<Ahead>) = found.map { it.danger.id }.toSet()
}
