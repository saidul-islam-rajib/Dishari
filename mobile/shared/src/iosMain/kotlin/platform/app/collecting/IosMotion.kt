package platform.app.collecting

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.useContents
import kotlinx.coroutines.channels.awaitClose
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.callbackFlow
import kotlinx.coroutines.flow.getAndUpdate
import kotlinx.coroutines.flow.updateAndGet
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
    private val listeners = MutableStateFlow(emptyList<(Motion) -> Unit>())

    override fun samples(): Flow<Motion> =
        callbackFlow {
            val listener: (Motion) -> Unit = { trySend(it) }
            if (listeners.getAndUpdate { it + listener }.isEmpty()) start()
            awaitClose {
                if (listeners.updateAndGet { it - listener }.isEmpty()) manager.stopAccelerometerUpdates()
            }
        }

    @OptIn(ExperimentalForeignApi::class)
    private fun start() {
        manager.accelerometerUpdateInterval = EVERY_SECONDS
        manager.startAccelerometerUpdatesToQueue(NSOperationQueue.mainQueue) { sample, _ ->
            sample?.let {
                val ago = (NSProcessInfo.processInfo.systemUptime - it.timestamp).seconds
                val motion = it.acceleration.useContents { toMotion(readUpTime() - ago) }
                listeners.value.forEach { tell -> tell(motion) }
            }
        }
    }
}

@OptIn(ExperimentalForeignApi::class)
internal fun CMAcceleration.toMotion(at: Duration) = Motion(at, -x * GRAVITY, -y * GRAVITY, -z * GRAVITY)
