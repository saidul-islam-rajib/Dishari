package platform.app.location

import android.content.Context
import android.location.Location
import android.location.LocationListener
import android.location.LocationManager
import android.os.Build
import android.os.Bundle
import android.os.Looper
import kotlinx.coroutines.channels.awaitClose
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.callbackFlow
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.LocationSource
import kotlin.time.Duration
import kotlin.time.Duration.Companion.nanoseconds

class AndroidLocationSource(
    private val context: Context,
) : LocationSource {
    override fun fixes(every: Duration): Flow<Fix> =
        callbackFlow {
            val manager = context.getSystemService(LocationManager::class.java)
            val listener =
                object : LocationListener {
                    override fun onLocationChanged(location: Location) {
                        trySend(location.toFix())
                    }

                    override fun onProviderEnabled(provider: String) = Unit

                    override fun onProviderDisabled(provider: String) = Unit

                    @Deprecated("Needed by phones before Android 10")
                    override fun onStatusChanged(
                        provider: String?,
                        status: Int,
                        extras: Bundle?,
                    ) = Unit
                }

            if (LocationManager.GPS_PROVIDER !in manager.allProviders) close()

            try {
                manager.requestLocationUpdates(
                    LocationManager.GPS_PROVIDER,
                    every.inWholeMilliseconds,
                    0f,
                    listener,
                    Looper.getMainLooper(),
                )
            } catch (_: SecurityException) {
                close()
            } catch (_: IllegalArgumentException) {
                close()
            }
            awaitClose { manager.removeUpdates(listener) }
        }
}

internal fun Location.toFix() =
    Fix(
        place = Place(latitude, longitude),
        accuracyMetres = if (hasAccuracy()) accuracy.toDouble() else UNKNOWN_ACCURACY,
        at = elapsedRealtimeNanos.nanoseconds,
        speed = if (hasSpeed()) speed.toDouble() else null,
        speedAccuracy = if (hasSpeedAccuracy()) speedAccuracyMetersPerSecond.toDouble() else null,
        direction = if (hasBearing()) bearing.toDouble() else null,
        directionAccuracy = if (hasBearingAccuracy()) bearingAccuracyDegrees.toDouble() else null,
        isPretended = isPretended(),
    )

@Suppress("DEPRECATION")
private fun Location.isPretended() = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) isMock else isFromMockProvider

private const val UNKNOWN_ACCURACY = 1000.0
