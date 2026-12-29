package platform.app.location

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.useContents
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.channels.awaitClose
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.callbackFlow
import kotlinx.coroutines.flow.flowOn
import platform.CoreLocation.CLActivityTypeAutomotiveNavigation
import platform.CoreLocation.CLLocation
import platform.CoreLocation.CLLocationManager
import platform.CoreLocation.CLLocationManagerDelegateProtocol
import platform.CoreLocation.kCLLocationAccuracyBestForNavigation
import platform.Foundation.NSError
import platform.Foundation.timeIntervalSinceNow
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.LocationSource
import platform.darwin.NSObject
import platform.posix.CLOCK_MONOTONIC_RAW
import platform.posix.clock_gettime_nsec_np
import kotlin.time.Duration
import kotlin.time.Duration.Companion.nanoseconds
import kotlin.time.Duration.Companion.seconds

class IosLocationSource : LocationSource {
    override fun fixes(every: Duration): Flow<Fix> =
        callbackFlow {
            val manager = CLLocationManager()
            val watcher =
                object : NSObject(), CLLocationManagerDelegateProtocol {
                    override fun locationManager(
                        manager: CLLocationManager,
                        didUpdateLocations: List<*>,
                    ) = didUpdateLocations.filterIsInstance<CLLocation>().forEach { trySend(it.toFix(readUpTime())) }

                    override fun locationManager(
                        manager: CLLocationManager,
                        didFailWithError: NSError,
                    ) = Unit
                }
            manager.delegate = watcher
            manager.desiredAccuracy = kCLLocationAccuracyBestForNavigation
            manager.activityType = CLActivityTypeAutomotiveNavigation
            manager.pausesLocationUpdatesAutomatically = false
            manager.allowsBackgroundLocationUpdates = true
            manager.showsBackgroundLocationIndicator = true
            manager.startUpdatingLocation()

            awaitClose {
                manager.stopUpdatingLocation()
                manager.delegate = null
            }
        }.flowOn(Dispatchers.Main)
}

@OptIn(ExperimentalForeignApi::class)
internal fun readUpTime(): Duration = clock_gettime_nsec_np(CLOCK_MONOTONIC_RAW.toUInt()).toLong().nanoseconds

@OptIn(ExperimentalForeignApi::class)
internal fun CLLocation.toFix(now: Duration) =
    Fix(
        place = coordinate.useContents { Place(latitude, longitude) },
        accuracyMetres = horizontalAccuracy.takeIf { it >= 0 } ?: UNKNOWN_ACCURACY,
        at = now + timestamp.timeIntervalSinceNow.seconds,
        speed = speed.takeIf { it >= 0 },
        speedAccuracy = speedAccuracy.takeIf { it >= 0 },
        direction = course.takeIf { it >= 0 },
        directionAccuracy = courseAccuracy.takeIf { it >= 0 },
        isPretended = sourceInformation?.isSimulatedBySoftware ?: false,
    )

private const val UNKNOWN_ACCURACY = 1000.0
