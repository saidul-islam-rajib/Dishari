package platform.app.riding

import platform.app.holemap.DangerType
import platform.app.holemap.Place
import platform.app.settings.SettingValues
import kotlin.math.min
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds

enum class WarningKind { Full, Repeat, Late }

data class Warning(
    val type: String,
    val isSeveral: Boolean,
    val kind: WarningKind,
    val metres: Double,
    val dangers: Set<String>,
)

data class ChoiceRules(
    val times: Int,
    val togetherMetres: Double,
    val closeMetres: Double,
    val speechTime: Duration,
    val beepTime: Duration,
    val speechGap: Duration,
    val lateTime: Duration,
    val lateMetres: Double,
    val vibratesWhenLate: Boolean,
    val againMetres: Double,
    val stillSpeed: Double,
) {
    companion object {
        fun from(settings: SettingValues) =
            ChoiceRules(
                times = settings.wholeNumber("warning.times"),
                togetherMetres = settings.number("warning.together_metres"),
                closeMetres = settings.number("warning.close_metres"),
                speechTime = settings.number("warning.speech_seconds").seconds,
                beepTime = settings.number("warning.beep_seconds").seconds,
                speechGap = settings.number("warning.speech_gap_seconds").seconds,
                lateTime = settings.number("warning.late_seconds").seconds,
                lateMetres = settings.number("warning.late_metres"),
                vibratesWhenLate = settings.isOn("warning.late_vibration"),
                againMetres = settings.number("warning.again_metres"),
                stillSpeed = settings.number("position.still_speed_kmh") / KMH_IN_METRES_PER_SECOND,
            )
    }
}

class WarningChoice(
    private val rules: ChoiceRules,
) {
    private class Told(
        val place: Place,
        var times: Int,
        var closestMetres: Double,
    )

    private class Spot(
        val type: DangerType,
        val members: List<Ahead>,
    ) {
        val metres = members.first().metres
        val isSerious = !type.canBeMuted
        val start = members.first().danger.place
        val end = members.last().danger.place
    }

    private val told = mutableMapOf<String, Told>()
    private var busyUntil = Duration.ZERO
    private var lastPlace: Place? = null
    private var lastSpokenType: String? = null

    fun choose(
        position: Position,
        ahead: List<Ahead>,
        wantedMetres: Double,
        types: Map<String, DangerType>,
        muted: Set<String> = emptySet(),
    ): Warning? {
        if (!position.isSteady || position.direction == null) return null
        forgetPassed(position, ahead)
        if (position.speed < rules.stillSpeed) return null

        val waiting =
            ahead
                .filter { types[it.danger.type]?.isHeard(muted) == true }
                .groupBy { it.danger.type }
                .flatMap { (type, dangers) -> join(types.getValue(type), dangers) }
                .onEach { spot -> if (spot.timesTold > 0) remember(spot, position, spot.timesTold) }
                .filter { it.timesTold < rules.times }
                .sortedBy { it.metres }

        val (late, early) = waiting.partition { isLate(it, position) }
        return late.firstNotNullOfOrNull { tellLate(it, position) }
            ?: nextOf(early, wantedMetres)?.takeIf { position.at >= busyUntil }?.let { tell(it, position) }
    }

    private fun DangerType.isHeard(muted: Set<String>) = on && !(canBeMuted && key in muted)

    private fun join(
        type: DangerType,
        dangers: List<Ahead>,
    ): List<Spot> =
        dangers
            .sortedBy { it.metres }
            .fold(mutableListOf<MutableList<Ahead>>()) { spots, next ->
                val isTogether =
                    spots.lastOrNull()?.let { next.metres - it.last().metres <= rules.togetherMetres } ?: false
                if (isTogether) spots.last() += next else spots += mutableListOf(next)
                spots
            }.map { Spot(type, it) }

    private val Spot.timesTold get() = members.maxOf { told[it.danger.id]?.times ?: 0 }

    private fun isLate(
        spot: Spot,
        position: Position,
    ) = spot.metres < rules.lateMetres || (spot.metres / position.speed).seconds < rules.lateTime

    private fun nextOf(
        early: List<Spot>,
        wantedMetres: Double,
    ): Spot? {
        val due = early.filter { it.metres <= wantedMetres * (rules.times - it.timesTold) / rules.times }
        val nearest = due.firstOrNull() ?: return null
        return early
            .filter { it in due || it.timesTold == 0 }
            .filter { it.metres <= nearest.metres + rules.closeMetres }
            .minWith(compareByDescending<Spot> { it.isSerious }.thenBy { it.metres })
    }

    private fun tellLate(
        spot: Spot,
        position: Position,
    ): Warning? {
        val isFirst = spot.timesTold == 0
        remember(spot, position, rules.times)
        return if (isFirst && rules.vibratesWhenLate) spot.toWarning(WarningKind.Late) else null
    }

    private fun tell(
        spot: Spot,
        position: Position,
    ): Warning {
        val isNearLast =
            lastPlace?.let {
                (min(it.metresTo(spot.start), it.metresTo(spot.end)) / position.speed).seconds <
                    rules.speechGap
            }
                ?: false
        val isRepeat = isNearLast && spot.timesTold == 0 && (spot.type.key == lastSpokenType || !spot.isSerious)
        remember(spot, position, spot.timesTold + 1)
        lastPlace = spot.end

        if (isRepeat) {
            busyUntil = position.at + rules.beepTime
            return spot.toWarning(WarningKind.Repeat)
        }

        busyUntil = position.at + rules.speechTime
        lastSpokenType = spot.type.key
        return spot.toWarning(WarningKind.Full)
    }

    private fun Spot.toWarning(kind: WarningKind) =
        Warning(type.key, members.size > 1, kind, metres, members.map { it.danger.id }.toSet())

    private fun remember(
        spot: Spot,
        position: Position,
        times: Int,
    ) = spot.members.forEach {
        val place = it.danger.place
        told.getOrPut(it.danger.id) { Told(place, times, position.place.metresTo(place)) }.times = times
    }

    private fun forgetPassed(
        position: Position,
        ahead: List<Ahead>,
    ) {
        val stillAhead = ahead.map { it.danger.id }.toSet()
        told.entries.removeAll { (id, known) ->
            val metres = position.place.metresTo(known.place)
            known.closestMetres = min(known.closestMetres, metres)
            id !in stillAhead && metres - known.closestMetres >= rules.againMetres
        }
    }
}
