package platform.app.android

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import platform.app.riding.AndroidRideBackground
import platform.app.riding.SelfStart

class RideStarter : BroadcastReceiver() {
    override fun onReceive(
        context: Context,
        intent: Intent,
    ) {
        val device = (context.applicationContext as PhoneApplication).device
        val isRide = intent.action == AndroidRideBackground.RIDE_NOTICED && AndroidRideBackground.isRideStart(intent)

        device.location.refresh()
        val isRestart = intent.action in RESTARTS
        if (isRestart) device.background.refresh()

        if (isRide || (isRestart && device.background.selfStart.value == SelfStart.On)) {
            device.prepareRide()
        }
    }

    private companion object {
        val RESTARTS = setOf(Intent.ACTION_BOOT_COMPLETED, Intent.ACTION_MY_PACKAGE_REPLACED)
    }
}
