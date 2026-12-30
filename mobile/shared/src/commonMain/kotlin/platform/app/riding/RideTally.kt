package platform.app.riding

import kotlinx.serialization.Serializable
import platform.app.signals.Delivery
import kotlin.time.Duration

@Serializable
data class RideCounts(
    val minutes: Int = 0,
    val pausedSeconds: Int = 0,
    val noMapSeconds: Int = 0,
    val warnings: Int = 0,
    val repeats: Int = 0,
    val late: Int = 0,
    val beeps: Int = 0,
    val failures: Int = 0,
    val restarts: Int = 0,
    val batteryUsed: Int? = null,
    val speeds: PassSpeeds = PassSpeeds(),
)

class RideTally(
    private var at: Duration,
    private val longestGap: Duration,
    private val battery: Int?,
    restarts: Int,
) {
    private class Times(
        var all: Duration = Duration.ZERO,
        var paused: Duration = Duration.ZERO,
        var noMap: Duration = Duration.ZERO,
    ) {
        fun add(more: Times) {
            all += more.all
            paused += more.paused
            noMap += more.noMap
        }
    }

    private val sure = Times()
    private var open = Times()
    private var counts = RideCounts(restarts = restarts)

    fun take(
        now: Duration,
        state: RideState,
        isMoving: Boolean,
    ) {
        val passed = now - at
        at = now
        open.all += passed

        when {
            passed > longestGap || state == RideState.Paused -> open.paused += passed
            state == RideState.NoMap -> open.noMap += passed
        }

        if (isMoving) {
            sure.add(open)
            open = Times()
        }
    }

    fun count(kind: WarningKind) {
        counts =
            when (kind) {
                WarningKind.Full -> counts.copy(warnings = counts.warnings + 1)
                WarningKind.Repeat -> counts.copy(repeats = counts.repeats + 1)
                WarningKind.Late -> counts.copy(late = counts.late + 1)
            }
    }

    fun count(delivery: Delivery) {
        counts =
            when (delivery) {
                Delivery.Given -> counts
                Delivery.Replaced -> counts.copy(beeps = counts.beeps + 1)
                Delivery.Lost -> counts.copy(failures = counts.failures + 1)
            }
    }

    fun count(pass: Pass) {
        counts = counts.copy(speeds = counts.speeds + pass)
    }

    fun finish(batteryNow: Int?): RideCounts =
        counts.copy(
            minutes = sure.all.inWholeMinutes.toInt(),
            pausedSeconds = sure.paused.inWholeSeconds.toInt(),
            noMapSeconds = sure.noMap.inWholeSeconds.toInt(),
            batteryUsed = battery?.let { start -> batteryNow?.let { start - it } }?.takeIf { it >= 0 },
            speeds = counts.speeds.rounded(),
        )
}
