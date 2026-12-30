package platform.app.emergency

import platform.app.collecting.Motion
import platform.app.riding.Fix
import platform.app.riding.KMH_IN_METRES_PER_SECOND
import platform.app.settings.SettingValues
import kotlin.math.abs
import kotlin.math.sqrt
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

data class CrashRules(
    val leastHit: Double,
    val leastSpeed: Double,
    val stillSpeed: Double,
    val leastSlowing: Double,
    val dropWithin: Duration,
    val stillFor: Duration,
) {
    companion object {
        fun from(settings: SettingValues) =
            CrashRules(
                leastHit = settings.number("crash.least_hit"),
                leastSpeed = settings.number("crash.least_kmh") / KMH_IN_METRES_PER_SECOND,
                stillSpeed = settings.number("crash.still_kmh") / KMH_IN_METRES_PER_SECOND,
                leastSlowing = settings.number("crash.least_slowing"),
                dropWithin = settings.wholeNumber("crash.drop_seconds").seconds,
                stillFor = settings.wholeNumber("crash.still_seconds").seconds,
            )
    }
}

class CrashFinder(
    private val rules: CrashRules,
) {
    private data class Pace(
        val at: Duration,
        val speed: Double,
    )

    private data class Hit(
        val at: Duration,
        val before: Pace,
        val heardAfter: Boolean = false,
        val slowSince: Duration? = null,
    )

    private var pace: Pace? = null
    private var hit: Hit? = null
    private var force: Double? = null
    private var movedAt: Duration? = null
    private var lastMotion: Duration? = null

    fun take(fix: Fix): Duration? {
        val speed = fix.speed ?: return null
        if (!fix.isReal || fix.isPretended || pace?.let { fix.at <= it.at } == true) return null
        pace = Pace(fix.at, speed)
        hit = hit?.let { if (fix.at > it.at) follow(it, fix.at, speed) else it }
        return settle(fix.at)
    }

    fun take(motion: Motion): Duration? {
        val last = lastMotion
        if (last != null && motion.at <= last) return null
        lastMotion = motion.at
        val strength = sqrt(motion.x * motion.x + motion.y * motion.y + motion.z * motion.z)
        val usual = force

        if (usual == null || last == null || motion.at - last > LONGEST_PAUSE) {
            force = strength
            movedAt = motion.at
            return null
        }

        val passed = motion.at - last
        if (abs(strength - usual) > QUIET) movedAt = motion.at
        force = usual + (strength - usual) * (passed / (passed + SMOOTH_OVER))
        if (abs(strength - GRAVITY) >= rules.leastHit) note(motion.at)
        return settle(motion.at)
    }

    private fun note(at: Duration) {
        val before = pace ?: return
        if (before.speed >= rules.leastSpeed && at - before.at <= OLDEST_PACE) hit = Hit(at, before)
    }

    private fun follow(
        hit: Hit,
        at: Duration,
        speed: Double,
    ): Hit? =
        when {
            speed <= rules.stillSpeed && hit.slowSince != null -> hit
            speed <= rules.stillSpeed && isSudden(hit, at, speed) -> hit.copy(heardAfter = true, slowSince = at)
            speed <= rules.stillSpeed || hit.slowSince != null || at - hit.at > rules.dropWithin -> null
            else -> hit.copy(heardAfter = true)
        }

    private fun isSudden(
        hit: Hit,
        at: Duration,
        speed: Double,
    ) = at - hit.at <= rules.dropWithin &&
        (hit.before.speed - speed) / ((at - hit.before.at) / 1.seconds) >= rules.leastSlowing

    private fun settle(now: Duration): Duration? {
        val open = hit ?: return null
        val slowSince = open.slowSince
        val isStill =
            if (slowSince != null) {
                now - slowSince >= rules.stillFor
            } else {
                !open.heardAfter && now - open.at >= rules.dropWithin + rules.stillFor && isQuiet(now)
            }

        if (isStill) {
            hit = null
            return open.at
        }
        if (slowSince == null && now - open.at > rules.dropWithin + rules.stillFor + LONGEST_SILENCE) hit = null
        return null
    }

    private fun isQuiet(now: Duration): Boolean {
        val heard = lastMotion ?: return false
        return now - heard < LONGEST_PAUSE && movedAt?.let { now - it >= rules.stillFor } == true
    }

    private companion object {
        const val GRAVITY = 9.80665
        const val QUIET = 0.8
        val SMOOTH_OVER = 500.milliseconds
        val LONGEST_PAUSE = 1.seconds
        val OLDEST_PACE = 5.seconds
        val LONGEST_SILENCE = 30.seconds
    }
}
