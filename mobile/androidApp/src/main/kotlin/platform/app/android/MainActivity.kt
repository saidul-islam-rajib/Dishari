package platform.app.android

import android.os.Build
import android.os.Bundle
import android.view.KeyEvent
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch
import platform.app.App
import platform.app.Device
import platform.app.collecting.AndroidFilmCamera
import platform.app.emergency.AndroidSms
import platform.app.emergency.AndroidVolumeKeys
import platform.app.emergency.CrashStep
import platform.app.location.AndroidLocationAccess
import platform.app.reporting.AndroidCamera

class MainActivity : ComponentActivity() {
    private val device: Device get() = (application as PhoneApplication).device

    override fun onResume() {
        super.onResume()
        device.location.refresh()
        device.background.refresh()
        device.prepareRide()
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        (device.location as AndroidLocationAccess).attach(this)
        (device.sms as AndroidSms).attach(this)
        (device.camera as AndroidCamera).attach(this)
        (device.filmCamera as AndroidFilmCamera).attach(this)
        (application as PhoneApplication).background.attach(this)
        lifecycleScope.launch {
            device
                .open()
                .crash.step
                .map { it is CrashStep.Asking }
                .distinctUntilChanged()
                .collect(::showOverLock)
        }
        setContent { App(device) }
    }

    override fun onKeyDown(
        keyCode: Int,
        event: KeyEvent,
    ): Boolean {
        (device.volumeKeys as AndroidVolumeKeys).take(event)
        return super.onKeyDown(keyCode, event)
    }

    private fun showOverLock(isNeeded: Boolean) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O_MR1) {
            setShowWhenLocked(isNeeded)
            setTurnScreenOn(isNeeded)
        }
    }
}
