package platform.app.replaying

import kotlinx.serialization.Serializable
import platform.app.riding.Pass
import platform.app.riding.PassWatch
import platform.app.riding.Ride
import platform.app.riding.RidePasses
import platform.app.riding.RideRules
import platform.app.riding.SpeedRules
import platform.app.riding.WarningKind
import platform.app.settings.SettingValues
import kotlin.math.roundToInt

@Serializable
data class ReplayedWarning(
    val atMs: Long,
    val type: String,
    val kind: WarningKind,
    val metres: Int,
    val dangers: Set<String>,
)

data class ReplayedRide(
    val warnings: List<ReplayedWarning>,
    val passes: RidePasses,
)

class RideReplay(
    private val builtIn: Map<String, String>,
) {
    fun run(saved: SavedRide): ReplayedRide {
        val settings = SettingValues(builtIn, saved.settings)
        val ride = Ride(RideRules.from(settings))
        val watch = PassWatch(settings.number("passes.near_metres"), SpeedRules.from(settings))
        val map = saved.map.open()
        val warnings = mutableListOf<ReplayedWarning>()
        val passes = mutableListOf<Pass>()
        val fixes = ArrayDeque(saved.check().fixes)
        val end = fixes.last().at
        var at = fixes.first().at

        while (at <= end) {
            while (fixes.isNotEmpty() && fixes.first().at <= at) ride.take(fixes.removeFirst())
            val now = saved.startedAt + at
            val moment = ride.check(at, now, map, saved.muted)
            moment.warning?.let {
                val metres = it.metres.roundToInt()
                warnings += ReplayedWarning(at.inWholeMilliseconds, it.type, it.kind, metres, it.dangers)
            }
            passes +=
                watch.take(
                    moment,
                    map.activeDangers(now),
                    { it.type in saved.muted && map.types[it.type]?.canBeMuted == true },
                    now,
                )
            at += ride.rules.distance.checkEvery
        }
        return ReplayedRide(warnings, RidePasses(saved.startedAt, passes + watch.finish()))
    }
}
