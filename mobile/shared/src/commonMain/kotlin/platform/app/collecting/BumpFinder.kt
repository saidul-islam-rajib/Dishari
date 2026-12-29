package platform.app.collecting

import platform.app.riding.Fix
import platform.app.riding.KMH_IN_METRES_PER_SECOND
import platform.app.settings.SettingValues
import kotlin.math.abs
import kotlin.math.acos
import kotlin.math.sqrt
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

data class BumpRules(
    val leastSpeed: Double,
    val leastStrength: Double,
    val timesRoughness: Double,
) {
    companion object {
        fun from(settings: SettingValues) =
            BumpRules(
                leastSpeed = settings.number("bumps.least_kmh") / KMH_IN_METRES_PER_SECOND,
                leastStrength = settings.number("bumps.least_strength"),
                timesRoughness = settings.number("bumps.times_roughness"),
            )
    }
}

data class Bump(
    val at: Duration,
    val point: TrackPoint,
    val strength: Double,
    val startsDown: Boolean,
    val shape: List<Double>,
)

class BumpFinder(
    private val rules: BumpRules,
) {
    private data class Sample(
        val at: Duration,
        val force: Vector,
        val up: Double,
    )

    private data class Knock(
        val from: Duration,
        val to: Duration,
    )

    private val track = Track()
    private val samples = ArrayDeque<Sample>()
    private val waiting = ArrayDeque<Knock>()
    private var gravity: Vector? = null
    private var up = 0.0
    private var roughness = 0.0
    private var open: Knock? = null

    fun take(fix: Fix): List<Bump> {
        track.take(fix)
        return settle()
    }

    fun take(motion: Motion): List<Bump> {
        val force = Vector(motion.x, motion.y, motion.z)
        val last = samples.lastOrNull()
        if (last != null && motion.at <= last.at) return emptyList()

        if (last == null || motion.at - last.at > LONGEST_PAUSE) {
            restart(force)
            samples.addLast(Sample(motion.at, force, 0.0))
            return emptyList()
        }

        val passed = motion.at - last.at
        val down = gravity ?: force
        up += (force.along(down) - down.length - up) * share(passed, SMOOTH_OVER)
        gravity = down.towards(force, share(passed, GRAVITY_OVER))
        samples.addLast(Sample(motion.at, force, up))
        while (samples.first().at < motion.at - KEPT) samples.removeFirst()
        watch(motion.at, passed)
        return settle()
    }

    private fun restart(force: Vector) {
        samples.clear()
        waiting.clear()
        open = null
        gravity = force
        up = 0.0
        roughness = 0.0
    }

    private fun watch(
        at: Duration,
        passed: Duration,
    ) {
        val current = open

        if (abs(up) >= threshold()) {
            open = current?.copy(to = at) ?: Knock(at, at)
        } else if (current != null && at - current.to > APART) {
            waiting.addLast(current)
            open = null
        } else if (current == null) {
            roughness += (up * up - roughness) * share(passed, ROUGHNESS_OVER)
        }
    }

    private fun threshold() = maxOf(rules.leastStrength, rules.timesRoughness * sqrt(roughness))

    private fun settle(): List<Bump> {
        val now = samples.lastOrNull()?.at ?: return emptyList()
        val found = mutableListOf<Bump>()

        while (waiting.isNotEmpty()) {
            val knock = waiting.first()
            val isPlaced = track.lastAt?.let { it >= knock.from } ?: false
            val isLate = now - knock.to > LONGEST_WAIT
            if (now - knock.to < LOOK_AFTER || (!isPlaced && !isLate)) break
            waiting.removeFirst()
            toBump(knock)?.let(found::add)
        }

        return found
    }

    private fun toBump(knock: Knock): Bump? {
        val around = samples.filter { it.at in knock.from - LOOK_BEFORE..knock.to + LOOK_AFTER }
        if (hasFallen(around, knock)) return null
        val hit = around.filter { it.at in knock.from - DIP_BEFORE..knock.to }
        val peak = hit.maxBy { abs(it.up) }
        val first = hit.first { abs(it.up) >= abs(peak.up) * FIRST_SHARE }
        val point = track.pointAt(first.at)?.takeIf { it.speed >= rules.leastSpeed } ?: return null

        return Bump(
            at = first.at,
            point = point,
            strength = abs(peak.up),
            startsDown = first.up < 0,
            shape = around.filter { it.at in first.at - SHAPE_BEFORE..first.at + SHAPE_AFTER }.map { it.up },
        )
    }

    private fun hasFallen(
        around: List<Sample>,
        knock: Knock,
    ): Boolean {
        var floatsSince: Duration? = null

        around.forEach {
            floatsSince = if (it.force.length < FLOATING) floatsSince ?: it.at else null
            if (floatsSince?.let { start -> it.at - start > LONGEST_FLOAT } == true) return true
        }

        val before = around.filter { it.at < knock.from - DIP_BEFORE }.map { it.force }
        val after = around.filter { it.at > knock.to + APART }.map { it.force }
        return before.isNotEmpty() && after.isNotEmpty() && before.middle().angleTo(after.middle()) > MOST_TURN
    }

    private fun share(
        passed: Duration,
        over: Duration,
    ) = passed / (passed + over)

    private companion object {
        val SMOOTH_OVER = 15.milliseconds
        val GRAVITY_OVER = 2.seconds
        val ROUGHNESS_OVER = 5.seconds
        val LONGEST_PAUSE = 1.seconds
        val KEPT = 12.seconds
        val APART = 300.milliseconds
        val DIP_BEFORE = 200.milliseconds
        val LOOK_BEFORE = 1500.milliseconds
        val LOOK_AFTER = 1500.milliseconds
        val LONGEST_WAIT = 6.seconds
        val LONGEST_FLOAT = 200.milliseconds
        val SHAPE_BEFORE = 500.milliseconds
        val SHAPE_AFTER = 1.seconds
        const val FLOATING = 2.0
        const val FIRST_SHARE = 0.4
        const val MOST_TURN = 0.7
    }
}

private data class Vector(
    val x: Double,
    val y: Double,
    val z: Double,
) {
    val length: Double get() = sqrt(dot(this))

    fun along(other: Vector): Double = if (other.length == 0.0) 0.0 else dot(other) / other.length

    fun towards(
        other: Vector,
        share: Double,
    ) = Vector(x + (other.x - x) * share, y + (other.y - y) * share, z + (other.z - z) * share)

    fun angleTo(other: Vector): Double {
        val lengths = length * other.length
        return if (lengths == 0.0) 0.0 else acos((dot(other) / lengths).coerceIn(-1.0, 1.0))
    }

    fun dot(other: Vector) = x * other.x + y * other.y + z * other.z
}

private fun List<Vector>.middle() = Vector(sumOf { it.x } / size, sumOf { it.y } / size, sumOf { it.z } / size)
