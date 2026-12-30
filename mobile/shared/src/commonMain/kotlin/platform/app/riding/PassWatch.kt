package platform.app.riding

import kotlinx.serialization.Serializable
import platform.app.holemap.Danger
import kotlin.time.Instant

@Serializable
enum class PassResult { Warned, WarnedLate, OtherLane, OppositeSide, OtherRoad, Muted, PositionUnsure, NotGiven }

@Serializable
data class Pass(
    val dangerId: String,
    val type: String,
    val at: Instant,
    val result: PassResult,
    val verdict: Verdict? = null,
    val speed: PassSpeed? = null,
)

class PassWatch(
    private val nearMetres: Double,
    speeds: SpeedRules,
) {
    private class Near(
        val type: String,
        var at: Instant,
        var closestMetres: Double,
        var result: PassResult,
        var speed: PassSpeed?,
    )

    private val trail = SpeedTrail(speeds)
    private val near = mutableMapOf<String, Near>()
    private val told = mutableMapOf<String, PassResult>()

    fun take(
        moment: RideMoment,
        dangers: List<Danger>,
        muted: (Danger) -> Boolean,
        now: Instant,
    ): List<Pass> {
        val position = moment.position ?: return emptyList()
        val place = position.place
        trail.take(position)
        moment.warning?.let { warning ->
            val result = if (warning.kind == WarningKind.Late) PassResult.WarnedLate else PassResult.Warned
            warning.dangers.filter { it !in told }.forEach { told[it] = result }
        }
        val left = near.keys.toMutableSet()

        dangers.forEach { danger ->
            val metres = place.metresTo(danger.place)
            val known = near[danger.id]
            if (metres > if (known == null) nearMetres else nearMetres * LEFT_AFTER) return@forEach
            left -= danger.id
            val result = judge(moment, danger, muted)

            if (known == null) {
                near[danger.id] = Near(danger.type, now, metres, result, trail.read())
            } else {
                if (metres < known.closestMetres) {
                    known.closestMetres = metres
                    known.at = now
                    known.speed = trail.read()
                }
                if (result != PassResult.OtherRoad) known.result = result
            }
        }
        return left.map(::close)
    }

    fun finish(): List<Pass> = near.keys.toList().map(::close)

    private fun close(id: String): Pass {
        val passed = near.getValue(id)
        near -= id
        return Pass(id, passed.type, passed.at, told.remove(id) ?: passed.result, speed = passed.speed)
    }

    private fun judge(
        moment: RideMoment,
        danger: Danger,
        muted: (Danger) -> Boolean,
    ): PassResult =
        when {
            muted(danger) -> PassResult.Muted
            danger.id in moment.view.inOtherLanes -> PassResult.OtherLane
            !moment.view.shows(danger) -> PassResult.OppositeSide
            danger.id in moment.ahead -> PassResult.NotGiven
            moment.position?.isSteady != true -> PassResult.PositionUnsure
            else -> PassResult.OtherRoad
        }

    private companion object {
        const val LEFT_AFTER = 2
    }
}
