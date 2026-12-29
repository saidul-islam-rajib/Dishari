package platform.app.riding

import platform.AVFAudio.AVAudioSession
import platform.AVFAudio.AVAudioSessionPortBuiltInReceiver
import platform.AVFAudio.AVAudioSessionPortBuiltInSpeaker
import platform.AVFAudio.AVAudioSessionPortDescription
import platform.AVFAudio.currentRoute
import platform.AVFAudio.outputVolume
import platform.CoreLocation.CLLocationManager
import platform.Foundation.NSProcessInfo
import platform.Foundation.isLowPowerModeEnabled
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

    override fun openSettings(trouble: Trouble) = openPhoneSettings()

    private companion object {
        const val WHOLE = 100
        val OWN = setOf(AVAudioSessionPortBuiltInSpeaker, AVAudioSessionPortBuiltInReceiver)
    }
}
