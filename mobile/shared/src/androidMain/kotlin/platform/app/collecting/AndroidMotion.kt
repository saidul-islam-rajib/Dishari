package platform.app.collecting

import android.content.Context
import android.hardware.Sensor
import android.hardware.SensorEvent
import android.hardware.SensorEventListener
import android.hardware.SensorManager
import kotlinx.coroutines.channels.awaitClose
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.callbackFlow
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.nanoseconds

class AndroidMotion(
    private val context: Context,
) : MotionSource {
    override fun samples(): Flow<Motion> =
        callbackFlow {
            val manager = context.getSystemService(SensorManager::class.java)
            val listener =
                object : SensorEventListener {
                    override fun onSensorChanged(event: SensorEvent) {
                        val (x, y, z) = event.values.map(Float::toDouble)
                        trySend(Motion(event.timestamp.nanoseconds, x, y, z))
                    }

                    override fun onAccuracyChanged(
                        sensor: Sensor?,
                        accuracy: Int,
                    ) = Unit
                }

            manager.getDefaultSensor(Sensor.TYPE_ACCELEROMETER)?.let {
                manager.registerListener(
                    listener,
                    it,
                    EVERY.inWholeMicroseconds.toInt(),
                    TOGETHER.inWholeMicroseconds.toInt(),
                )
            }
            awaitClose { manager.unregisterListener(listener) }
        }

    private companion object {
        val EVERY = 10.milliseconds
        val TOGETHER = 200.milliseconds
    }
}
