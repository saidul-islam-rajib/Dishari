package platform.app.android

import android.app.Application
import platform.app.Device
import platform.app.createAndroidDevice
import platform.app.reporting.AndroidLaterSending
import platform.app.riding.AndroidRideBackground

class PhoneApplication : Application() {
    val background by lazy { AndroidRideBackground(this, RideService::class.java, RideStarter::class.java) }
    val device: Device by lazy {
        createAndroidDevice(
            this,
            background,
            AndroidLaterSending(this, SendService::class.java),
        )
    }
}
