package platform.app.android

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import platform.app.App
import platform.app.Device
import platform.app.collecting.AndroidFilmCamera
import platform.app.emergency.AndroidSms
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
        setContent { App(device) }
    }
}
