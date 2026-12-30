package platform.app.riding

import platform.app.holemap.Place
import platform.app.holemap.turn
import platform.app.settings.SettingValues
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.sign
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

enum class MoveKind { Braking, Swerving }

data class SuddenMove(
    val kind: MoveKind,
    val place: Place,
    val direction: Double?,
)

data class MoveRules(
    val leastSpeed: Double,
    val leastSlowing: Double,
    val leastSwerve: Double,
    val worstAccuracyMetres: Double,
    val quietFor: Duration,
) {
    companion object {
        fun from(settings: SettingValues) =
            MoveRules(
                leastSpeed = settings.number("moves.least_kmh") / KMH_IN_METRES_PER_SECOND,
                leastSlowing = settings.number("moves.least_slowing"),
                leastSwerve = settings.number("moves.least_swerve"),
                worstAccuracyMetres = settings.number("moves.worst_metres"),
                quietFor = settings.wholeNumber("moves.quiet_seconds").seconds,
            )
    }
}

class SuddenMoveFinder(
    private val rules: MoveRules,
) {
    private data class Step(
        val fix: Fix,
        val speed: Double,
    )

    private data class Slowing(
        val from: Double,
        val to: Step,
    ) {
        val middle get() = (from + to.speed) / 2
    }

    private data class Swing(
        val side: Double,
        val at: Duration,
    )

    private var last: Step? = null
    private var slowing: Slowing? = null
    private var swing: Swing? = null
    private var quietUntil = Duration.ZERO

    fun take(fix: Fix): SuddenMove? {
        val before = last
        if (before != null && fix.at <= before.fix.at) return null
        val now = fix.speed?.takeIf { isGood(fix) }?.let { Step(fix, it) }

        if (now == null || before == null || fix.at - before.fix.at !in SHORTEST_STEP..LONGEST_STEP) {
            if (now == null || before == null || fix.at - before.fix.at > LONGEST_STEP) restart(now)
            return null
        }

        last = now
        val move = findBraking(before, now) ?: findSwerve(before, now)
        if (move == null || fix.at < quietUntil) return null
        quietUntil = fix.at + rules.quietFor
        return move
    }

    private fun restart(step: Step?) {
        last = step
        slowing = null
        swing = null
    }

    private fun findBraking(
        before: Step,
        now: Step,
    ): SuddenMove? {
        val sure = slowing?.takeIf { now.speed <= it.middle }?.to?.fix
        val lost = before.speed - now.speed
        val isHard = before.speed >= rules.leastSpeed && lost / seconds(before, now) >= rules.leastSlowing
        slowing = if (isHard) Slowing(before.speed, now) else null
        return sure?.let { SuddenMove(MoveKind.Braking, it.place, it.direction) }
    }

    private fun findSwerve(
        before: Step,
        now: Step,
    ): SuddenMove? {
        val push = findPush(before, now) ?: return null
        if (abs(push) < rules.leastSwerve) return null
        val earlier = swing?.takeIf { now.fix.at - it.at <= LONGEST_SWERVE }
        val isBack = earlier != null && earlier.side != push.sign
        swing = if (isBack) null else Swing(push.sign, now.fix.at)
        return if (isBack) SuddenMove(MoveKind.Swerving, now.fix.place, now.fix.direction) else null
    }

    private fun findPush(
        before: Step,
        now: Step,
    ): Double? {
        val from = before.fix.direction ?: return null
        val to = now.fix.direction ?: return null
        if (minOf(before.speed, now.speed) < rules.leastSpeed) return null
        if (listOf(before, now).any { (it.fix.directionAccuracy ?: 0.0) > WORST_DIRECTION }) return null
        return (before.speed + now.speed) / 2 * turn(from, to) * PI / HALF_CIRCLE / seconds(before, now)
    }

    private fun isGood(fix: Fix) = fix.isReal && !fix.isPretended && fix.accuracyMetres <= rules.worstAccuracyMetres

    private fun seconds(
        before: Step,
        now: Step,
    ) = (now.fix.at - before.fix.at) / 1.seconds

    private companion object {
        const val HALF_CIRCLE = 180.0
        const val WORST_DIRECTION = 15.0
        val SHORTEST_STEP = 700.milliseconds
        val LONGEST_STEP = 2500.milliseconds
        val LONGEST_SWERVE = 4.seconds
    }
}
