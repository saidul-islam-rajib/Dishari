package platform.app.riding

import platform.app.holemap.MapCopy
import platform.app.holemap.RoadLine
import platform.app.settings.SettingValues
import kotlin.time.Duration
import kotlin.time.Instant

data class RideRules(
    val position: PositionRules,
    val road: RoadRules,
    val distance: DistanceRules,
    val choice: ChoiceRules,
) {
    companion object {
        fun from(settings: SettingValues) =
            RideRules(
                position = PositionRules.from(settings),
                road = RoadRules.from(settings),
                distance = DistanceRules.from(settings),
                choice = ChoiceRules.from(settings),
            )
    }
}

data class RideMoment(
    val position: Position?,
    val warning: Warning? = null,
) {
    val isPaused: Boolean get() = position?.isSteady != true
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
        lines: List<RoadLine> = emptyList(),
    ): RideMoment {
        val position = filter.positionAt(at)
        if (position?.isSteady != true) return RideMoment(position)

        roads.lines = lines
        roads.take(position)
        val ahead = roads.findAhead(position, map.activeDangers(now))
        val wanted = distance.metresFor(position, map.activeConditions(now), now)
        return RideMoment(position, choice.choose(position, ahead, wanted, map.types, muted))
    }
}
