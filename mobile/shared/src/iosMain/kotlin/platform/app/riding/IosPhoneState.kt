package platform.app.riding

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.io.files.Path
import platform.AVFAudio.AVAudioSession
import platform.AVFAudio.AVAudioSessionPortBuiltInReceiver
import platform.AVFAudio.AVAudioSessionPortBuiltInSpeaker
import platform.AVFAudio.AVAudioSessionPortDescription
import platform.AVFAudio.currentRoute
import platform.AVFAudio.outputVolume
import platform.CoreLocation.CLLocationManager
import platform.Foundation.NSFileManager
import platform.Foundation.NSFileSystemFreeSize
import platform.Foundation.NSHomeDirectory
import platform.Foundation.NSNumber
import platform.Foundation.NSProcessInfo
import platform.Foundation.NSProcessInfoThermalState
import platform.Foundation.isLowPowerModeEnabled
import platform.Foundation.thermalState
import platform.UIKit.UIApplication
import platform.UIKit.UIBackgroundRefreshStatus
import platform.UIKit.UIDevice
import platform.UIKit.UIDeviceBatteryState
import kotlin.math.roundToInt

class IosPhoneState(
    private val canShowNotices: () -> Boolean,
    private val openPhoneSettings: () -> Unit,
) : PhoneState {
    private val session = AVAudioSession.sharedInstance()

    override fun findTroubles(): Set<Trouble> =
        buildSet {
            val refresh = UIApplication.sharedApplication.backgroundRefreshStatus
            if (!CLLocationManager.locationServicesEnabled()) add(Trouble.LocationOff)
            if (refresh != UIBackgroundRefreshStatus.UIBackgroundRefreshStatusAvailable) add(Trouble.AppStopped)
            if (NSProcessInfo.processInfo.isLowPowerModeEnabled()) add(Trouble.BatterySaving)
            if (session.outputVolume == 0f) add(Trouble.SoundOff)
            if (!canShowNotices()) add(Trouble.NoNotices)
        }

    override fun nameListener(): String? =
        session.currentRoute.outputs
            .filterIsInstance<AVAudioSessionPortDescription>()
            .firstOrNull { it.portType !in OWN }
            ?.portName

    override fun readBattery(): Int? {
        val device = UIDevice.currentDevice
        device.batteryMonitoringEnabled = true
        val isUsed = device.batteryState == UIDeviceBatteryState.UIDeviceBatteryStateUnplugged
        return if (isUsed) (device.batteryLevel * WHOLE).roundToInt() else null
    }

    override fun isTooHot(): Boolean =
        NSProcessInfo.processInfo.thermalState >= NSProcessInfoThermalState.NSProcessInfoThermalStateSerious

    @OptIn(ExperimentalForeignApi::class)
    override fun readFreeMegabytes(folder: Path): Long {
        val room = NSFileManager.defaultManager.attributesOfFileSystemForPath(NSHomeDirectory(), null)
        val bytes = room?.get(NSFileSystemFreeSize) as? NSNumber
        return bytes?.let { it.longLongValue / BYTES_IN_MEGABYTE } ?: Long.MAX_VALUE
    }

    override fun openSettings(trouble: Trouble) = openPhoneSettings()

    private companion object {
        const val WHOLE = 100
        const val BYTES_IN_MEGABYTE = 1024 * 1024
        val OWN = setOf(AVAudioSessionPortBuiltInSpeaker, AVAudioSessionPortBuiltInReceiver)
    }
}
