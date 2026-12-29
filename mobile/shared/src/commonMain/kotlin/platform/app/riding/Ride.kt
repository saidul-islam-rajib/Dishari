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
    val choice: ChoiceRules,
    val news: NewsRules,
) {
    companion object {
        fun from(settings: SettingValues) =
            RideRules(
                position = PositionRules.from(settings),
                road = RoadRules.from(settings),
                distance = DistanceRules.from(settings),
                choice = ChoiceRules.from(settings),
                news = NewsRules.from(settings),
            )
    }
}

data class RideMoment(
    val position: Position?,
    val warning: Warning? = null,
    val coverage: Coverage = Coverage.Saved,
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
        if (position?.isSteady != true) return RideMoment(position)

        roads.lines = map.linesNear(position.place, rules.road.aheadMetres)
        roads.take(position)
        val ahead = roads.findAhead(position, map.activeDangers(now))
        val wanted = distance.metresFor(position, map.activeConditions(now), now)
        val warning = choice.choose(position, ahead, wanted, map.types, muted)
        return RideMoment(position, warning, map.coverageAt(position.place))
    }
}
