package platform.app.riding

import kotlinx.serialization.Serializable
import platform.app.settings.SettingValues
import kotlin.math.round

@Serializable
data class PassSpeed(
    val beforeKmh: Double,
    val atKmh: Double,
)

private const val PARTS = 10

data class SpeedRules(
    val beforeMetres: Double,
    val leastKmh: Double,
) {
    companion object {
        fun from(settings: SettingValues) =
            SpeedRules(settings.number("passes.compare_metres"), settings.number("passes.compare_kmh"))
    }
}

class SpeedTrail(
    private val rules: SpeedRules,
) {
    private class Step(
        val travelled: Double,
        val kmh: Double,
    )

    private val steps = ArrayDeque<Step>()
    private var last: Position? = null

    fun take(position: Position) {
        val before = last
        last = position

        if (!position.isSteady) {
            steps.clear()
            return
        }
        val moved = before?.place?.metresTo(position.place) ?: 0.0
        val travelled = (steps.lastOrNull()?.travelled ?: 0.0) + moved
        steps.addLast(Step(travelled, position.speed * KMH_IN_METRES_PER_SECOND))
        while (steps.size > 1 && travelled - steps[1].travelled >= rules.beforeMetres) steps.removeFirst()
    }

    fun read(): PassSpeed? {
        val now = steps.lastOrNull() ?: return null
        val before = steps.first()
        val isLongEnough = now.travelled - before.travelled >= rules.beforeMetres
        return PassSpeed(before.kmh, now.kmh).takeIf { isLongEnough && before.kmh >= rules.leastKmh }
    }
}

@Serializable
data class SpeedSums(
    val passes: Int = 0,
    val speed: Double = 0.0,
    val drop: Double = 0.0,
    val dropSquares: Double = 0.0,
) {
    operator fun plus(pass: PassSpeed): SpeedSums {
        val lost = pass.beforeKmh - pass.atKmh
        return SpeedSums(passes + 1, speed + pass.beforeKmh, drop + lost, dropSquares + lost * lost)
    }

    fun rounded() = SpeedSums(passes, speed.short(), drop.short(), dropSquares.short())

    private fun Double.short() = round(this * PARTS) / PARTS
}

@Serializable
data class PassSpeeds(
    val warned: SpeedSums = SpeedSums(),
    val late: SpeedSums = SpeedSums(),
    val silent: SpeedSums = SpeedSums(),
) {
    operator fun plus(pass: Pass): PassSpeeds {
        val speed = pass.speed ?: return this
        return when (pass.result) {
            PassResult.Warned -> copy(warned = warned + speed)
            PassResult.WarnedLate -> copy(late = late + speed)
            PassResult.Muted, PassResult.NotGiven -> copy(silent = silent + speed)
            else -> this
        }
    }

    fun rounded() = PassSpeeds(warned.rounded(), late.rounded(), silent.rounded())
}
