package platform.app.android

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import platform.app.App
import platform.app.Device
import platform.app.location.AndroidLocationAccess

class MainActivity : ComponentActivity() {
    private val device: Device get() = (application as PhoneApplication).device

    override fun onResume() {
        super.onResume()
        device.location.refresh()
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        (device.location as AndroidLocationAccess).attach(this)
        setContent { App(device) }
    }
}
