package platform.app.android

import android.app.Application
import platform.app.Device
import platform.app.createAndroidDevice

class PhoneApplication : Application() {
    val device: Device by lazy { createAndroidDevice(this) }
}
