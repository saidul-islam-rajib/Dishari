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

    override fun openSettings(trouble: Trouble) = openPhoneSettings()

    private companion object {
        val OWN = setOf(AVAudioSessionPortBuiltInSpeaker, AVAudioSessionPortBuiltInReceiver)
    }
}
