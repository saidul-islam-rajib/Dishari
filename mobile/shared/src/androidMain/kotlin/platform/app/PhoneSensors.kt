package platform.app

import android.content.Context
import android.content.pm.PackageManager
import android.os.Vibrator
import platform.app.support.PhonePart

internal fun findMissingParts(context: Context): Set<PhonePart> {
    val has = { feature: String -> context.packageManager.hasSystemFeature(feature) }

    return buildSet {
        if (!has(PackageManager.FEATURE_LOCATION_GPS)) add(PhonePart.Location)
        if (!has(PackageManager.FEATURE_SENSOR_ACCELEROMETER) || !has(PackageManager.FEATURE_SENSOR_GYROSCOPE)) {
            add(PhonePart.Motion)
        }
        if (!context.getSystemService(Vibrator::class.java).hasVibrator()) add(PhonePart.Vibration)
    }
}
