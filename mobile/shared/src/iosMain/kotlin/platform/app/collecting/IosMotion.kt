package platform.app.collecting

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.useContents
import kotlinx.coroutines.channels.awaitClose
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.callbackFlow
import platform.CoreMotion.CMAcceleration
import platform.CoreMotion.CMMotionManager
import platform.Foundation.NSOperationQueue
import platform.Foundation.NSProcessInfo
import platform.app.location.readUpTime
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds

private const val GRAVITY = 9.80665
private const val EVERY_SECONDS = 0.01

class IosMotion : MotionSource {
    private val manager = CMMotionManager()

    @OptIn(ExperimentalForeignApi::class)
    override fun samples(): Flow<Motion> =
        callbackFlow {
            manager.accelerometerUpdateInterval = EVERY_SECONDS
            manager.startAccelerometerUpdatesToQueue(NSOperationQueue.mainQueue) { sample, _ ->
                sample?.let {
                    val ago = (NSProcessInfo.processInfo.systemUptime - it.timestamp).seconds
                    it.acceleration.useContents { trySend(toMotion(readUpTime() - ago)) }
                }
            }
            awaitClose { manager.stopAccelerometerUpdates() }
        }
}

@OptIn(ExperimentalForeignApi::class)
internal fun CMAcceleration.toMotion(at: Duration) = Motion(at, -x * GRAVITY, -y * GRAVITY, -z * GRAVITY)
