package platform.app.riding

import kotlinx.io.files.Path
import platform.app.Device
import platform.app.Parts
import platform.app.agreements.LOCATION
import platform.app.holemap.Coverage
import platform.app.location.Access
import platform.app.signals.SignalWay
import platform.app.signals.workingWays

enum class Trouble(
    val stopsWarnings: Boolean,
    val canFix: Boolean = true,
) {
    NoAgreement(true),
    NoLocationRight(true),
    RoughLocation(true),
    LocationOff(true),
    NoMap(true, canFix = false),
    OutsideArea(true, canFix = false),
    AppStopped(false),
    StoppedBefore(false),
    BatterySaving(false),
    SoundOff(false),
    NoVoice(false),
    NoNotices(false),
}

interface PhoneState {
    fun findTroubles(): Set<Trouble>

    fun nameListener(): String?

    fun readBattery(): Int?

    fun openSettings(trouble: Trouble)

    fun isTooHot(): Boolean = false

    fun readFreeMegabytes(folder: Path): Long = Long.MAX_VALUE
}

object CalmPhone : PhoneState {
    override fun findTroubles() = emptySet<Trouble>()

    override fun nameListener(): String? = null

    override fun readBattery(): Int? = null

    override fun openSettings(trouble: Trouble) = Unit
}

data class RideCheck(
    val troubles: List<Trouble>,
    val listener: String?,
) {
    val canWarn: Boolean get() = troubles.none { it.stopsWarnings }
}

fun Device.checkRide(parts: Parts): RideCheck {
    val ways = workingWays(preferences.current.value.signals, vibration)
    val unused =
        buildSet {
            if (SignalWay.Voice !in ways) addAll(listOf(Trouble.SoundOff, Trouble.NoVoice))
            if (SignalWay.Text !in ways) add(Trouble.NoNotices)
        }
    val found =
        phone.findTroubles() +
            listOfNotNull(
                findLocationTrouble(),
                findMapTrouble(parts),
                Trouble.StoppedBefore.takeIf { parts.rides.wasStopped.value },
                Trouble.NoVoice.takeIf { parts.signals.hasNoVoice },
            )

    return RideCheck((found - unused).sorted(), phone.nameListener().takeIf { SignalWay.Voice in ways })
}

private fun Device.findLocationTrouble(): Trouble? =
    when {
        !answers.given.value.isAccepted(LOCATION) -> Trouble.NoAgreement
        location.state.value == Access.Exact -> null
        location.state.value == Access.Rough -> Trouble.RoughLocation
        else -> Trouble.NoLocationRight
    }

private fun findMapTrouble(parts: Parts): Trouble? {
    val map = parts.holeMap.copy.value
    val coverage = parts.rides.lastPlace?.let(map::coverageAt)

    return when {
        map.updatedAt == null || coverage == Coverage.NotSaved -> Trouble.NoMap
        coverage == Coverage.OutsideArea -> Trouble.OutsideArea
        else -> null
    }
}
