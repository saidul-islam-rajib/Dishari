package platform.app.location

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import platform.CoreLocation.CLAccuracyAuthorization
import platform.CoreLocation.CLLocationManager
import platform.CoreLocation.CLLocationManagerDelegateProtocol
import platform.CoreLocation.kCLAuthorizationStatusAuthorizedAlways
import platform.CoreLocation.kCLAuthorizationStatusAuthorizedWhenInUse
import platform.CoreLocation.kCLAuthorizationStatusNotDetermined
import platform.Foundation.NSURL
import platform.UIKit.UIApplication
import platform.UIKit.UIApplicationOpenSettingsURLString
import platform.darwin.NSObject

class IosLocationAccess : LocationAccess {
    private val manager = CLLocationManager()
    private val current = MutableStateFlow(read())
    private val watcher =
        object : NSObject(), CLLocationManagerDelegateProtocol {
            override fun locationManagerDidChangeAuthorization(manager: CLLocationManager) = refresh()
        }

    override val state: StateFlow<Access> = current.asStateFlow()

    init {
        manager.delegate = watcher
    }

    override fun refresh() {
        current.value = read()
    }

    override fun ask() = manager.requestWhenInUseAuthorization()

    override fun openPhoneSettings() {
        UIApplication.sharedApplication.openURL(
            NSURL(string = UIApplicationOpenSettingsURLString),
            emptyMap<Any?, Any>(),
            null,
        )
    }

    private fun read(): Access =
        when (manager.authorizationStatus) {
            kCLAuthorizationStatusAuthorizedAlways, kCLAuthorizationStatusAuthorizedWhenInUse -> readAccuracy()
            kCLAuthorizationStatusNotDetermined -> Access.NotAsked
            else -> Access.Refused
        }

    private fun readAccuracy(): Access =
        if (manager.accuracyAuthorization == CLAccuracyAuthorization.CLAccuracyAuthorizationFullAccuracy) {
            Access.Exact
        } else {
            Access.Rough
        }
}
