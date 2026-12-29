package platform.app.riding

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import platform.CoreLocation.CLLocationManager
import platform.CoreLocation.CLLocationManagerDelegateProtocol
import platform.CoreLocation.kCLAuthorizationStatusAuthorizedAlways
import platform.Foundation.NSError
import platform.app.storage.Storage
import platform.darwin.NSObject

class IosRideBackground(
    private val storage: Storage,
    private val run: RideRun,
    private val openPhoneSettings: () -> Unit,
) : RideBackground {
    private val manager = CLLocationManager()
    private val current = MutableStateFlow(read())
    private val watcher =
        object : NSObject(), CLLocationManagerDelegateProtocol {
            override fun locationManager(
                manager: CLLocationManager,
                didUpdateLocations: List<*>,
            ) = run.start()

            override fun locationManager(
                manager: CLLocationManager,
                didFailWithError: NSError,
            ) = Unit

            override fun locationManagerDidChangeAuthorization(manager: CLLocationManager) = refresh()
        }

    override val selfStart: StateFlow<SelfStart> = current.asStateFlow()

    init {
        manager.delegate = watcher
    }

    override fun refresh() {
        current.value = read()
    }

    override fun askSelfStart() {
        if (storage.read(ASKED) == null) {
            storage.write(ASKED, ASKED)
            manager.requestAlwaysAuthorization()
        } else {
            openPhoneSettings()
        }
    }

    override fun keepReady() {
        run.start()
        if (current.value == SelfStart.On) manager.startMonitoringSignificantLocationChanges()
    }

    override fun rest() {
        run.stop()
        manager.stopMonitoringSignificantLocationChanges()
    }

    private fun read(): SelfStart =
        when {
            !CLLocationManager.significantLocationChangeMonitoringAvailable() -> SelfStart.NotPossible
            manager.authorizationStatus == kCLAuthorizationStatusAuthorizedAlways -> SelfStart.On
            else -> SelfStart.NotAllowed
        }

    private companion object {
        const val ASKED = "self-start-asked"
    }
}
