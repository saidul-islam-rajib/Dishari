package platform.app.riding

import platform.app.holemap.Danger
import platform.app.holemap.RoadLane
import platform.app.settings.SettingValues
import kotlin.math.abs
import kotlin.math.exp
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.sqrt
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds

data class LaneRules(
    val isOn: Boolean,
    val sureShare: Double,
    val keptShare: Double,
    val keptFor: Duration,
    val lineErrorMetres: Double,
    val warnsWhenUnsure: Boolean,
) {
    companion object {
        private const val PERCENT = 100.0

        fun from(settings: SettingValues) =
            LaneRules(
                isOn = settings.isOn("lane.other_lanes_silent"),
                sureShare = settings.number("lane.sure_percent") / PERCENT,
                keptShare = settings.number("lane.kept_percent") / PERCENT,
                keptFor = settings.number("lane.kept_seconds").seconds,
                lineErrorMetres = settings.number("lane.line_error_metres"),
                warnsWhenUnsure = settings.isOn("lane.warn_when_unsure"),
            )
    }
}

class LaneChances(
    val shares: List<Double>,
    val sureLane: Int? = null,
) {
    val likeliest: Int = shares.indices.maxBy { shares[it] }

    fun shareOf(lanes: Set<Int>): Double = lanes.sumOf { shares[it] }
}

class LaneFinder(
    private val rules: LaneRules,
) {
    private class Sure(
        val lineId: String,
        val lane: Int,
        val at: Duration,
    )

    private var sure: Sure? = null

    fun find(
        match: RoadMatch?,
        position: Position,
    ): LaneChances? {
        val shares = findShares(match, position) ?: return null
        sure = findSure(shares, checkNotNull(match).line.shape.id, position.at)
        return LaneChances(shares, sure?.lane)
    }

    private fun findSure(
        shares: List<Double>,
        lineId: String,
        at: Duration,
    ): Sure? {
        val known = sure?.takeIf { it.lineId == lineId && it.lane in shares.indices && at - it.at <= rules.keptFor }
        val likeliest = shares.indices.maxBy { shares[it] }

        return when {
            shares[likeliest] > rules.sureShare -> Sure(lineId, likeliest, at)
            known == null -> null
            shares[known.lane] >= rules.keptShare -> Sure(lineId, known.lane, at)
            shares[likeliest] >= rules.keptShare -> null
            else -> known
        }
    }

    private fun findShares(
        match: RoadMatch?,
        position: Position,
    ): List<Double>? {
        val lanes = match?.line?.shape?.lanes ?: return null
        if (match.isAgainst || lanes.count < 1 || lanes.metres <= 0) return null

        val phoneError = max(position.accuracyMetres, position.uncertaintyMetres)
        val error = hypot(phoneError, rules.lineErrorMetres / sqrt(max(lanes.rides, 1).toDouble()))
        val start = -lanes.count * lanes.metres / 2
        val masses =
            (0 until lanes.count).map { lane ->
                val left = start + lane * lanes.metres
                shareBelow((left + lanes.metres - match.metresRight) / error) -
                    shareBelow((left - match.metresRight) / error)
            }
        val onRoad = masses.sum()
        return if (onRoad < LEAST_ON_ROAD) null else masses.map { it / onRoad }
    }

    fun isInOtherLane(
        ahead: Ahead,
        match: RoadMatch?,
        chances: LaneChances?,
    ): Boolean {
        if (!rules.isOn || chances == null || ahead.lineId != match?.line?.shape?.id) return false
        val lanes = ahead.danger.lanesOf(chances.shares.size)

        return when {
            lanes.isEmpty() -> false
            chances.sureLane != null -> chances.sureLane !in lanes
            rules.warnsWhenUnsure -> chances.shareOf(lanes) < 1 - rules.sureShare
            else -> chances.likeliest !in lanes
        }
    }

    private fun Danger.lanesOf(count: Int): Set<Int> =
        when (lane) {
            null -> emptySet()
            RoadLane.Left -> setOf(0)
            RoadLane.Right -> setOf(count - 1)
            RoadLane.Middle -> (1 until count - 1).toSet()
        }

    private companion object {
        const val LEAST_ON_ROAD = 0.5
    }
}

fun shareBelow(value: Double): Double {
    val step = 1 / (1 + STEP_SIZE * abs(value))
    val tail =
        exp(-value * value / 2) / CURVE_WIDTH *
            TAIL_PARTS.foldRight(0.0) { part, sum -> (sum + part) * step }
    return if (value >= 0) 1 - tail else tail
}

private const val STEP_SIZE = 0.2316419
private const val CURVE_WIDTH = 2.5066282746310002
private val TAIL_PARTS = listOf(0.319381530, -0.356563782, 1.781477937, -1.821255978, 1.330274429)
