package platform.app.riding

import android.Manifest
import android.app.ActivityManager
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.location.LocationManager
import android.media.AudioDeviceInfo
import android.media.AudioManager
import android.net.Uri
import android.os.BatteryManager
import android.os.Build
import android.os.PowerManager
import android.provider.Settings
import androidx.core.location.LocationManagerCompat
import kotlinx.io.files.Path
import java.io.File

class AndroidPhoneState(
    private val context: Context,
) : PhoneState {
    private val audio = context.getSystemService(AudioManager::class.java)

    override fun findTroubles(): Set<Trouble> =
        buildSet {
            val location = context.getSystemService(LocationManager::class.java)
            val activity = context.getSystemService(ActivityManager::class.java)
            val isLimited = Build.VERSION.SDK_INT >= Build.VERSION_CODES.P && activity.isBackgroundRestricted

            if (!LocationManagerCompat.isLocationEnabled(location)) add(Trouble.LocationOff)
            if (isLimited) add(Trouble.AppStopped)
            if (context.getSystemService(PowerManager::class.java).isPowerSaveMode) add(Trouble.BatterySaving)
            if (audio.getStreamVolume(AudioManager.STREAM_MUSIC) == 0) add(Trouble.SoundOff)
            if (!canShowNotices()) add(Trouble.NoNotices)
        }

    override fun nameListener(): String? =
        audio
            .getDevices(AudioManager.GET_DEVICES_OUTPUTS)
            .firstOrNull { it.type in LISTENERS }
            ?.productName
            ?.toString()

    override fun readBattery(): Int? {
        val battery = context.getSystemService(BatteryManager::class.java)
        if (battery.isCharging) return null
        return battery.getIntProperty(BatteryManager.BATTERY_PROPERTY_CAPACITY).takeIf { it in FULL }
    }

    override fun isTooHot(): Boolean =
        Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q &&
            context.getSystemService(PowerManager::class.java).currentThermalStatus >=
            PowerManager.THERMAL_STATUS_SEVERE

    override fun readFreeMegabytes(folder: Path): Long {
        val place = generateSequence(File(folder.toString())) { it.parentFile }.first { it.exists() }
        return place.usableSpace / BYTES_IN_MEGABYTE
    }

    override fun openSettings(trouble: Trouble) {
        val screen =
            when (trouble) {
                Trouble.LocationOff -> {
                    Intent(Settings.ACTION_LOCATION_SOURCE_SETTINGS)
                }

                Trouble.BatterySaving -> {
                    Intent(Settings.ACTION_BATTERY_SAVER_SETTINGS)
                }

                Trouble.SoundOff -> {
                    Intent(Settings.ACTION_SOUND_SETTINGS)
                }

                Trouble.NoVoice -> {
                    Intent(VOICE_SETTINGS)
                }

                Trouble.NoNotices -> {
                    Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS)
                        .putExtra(Settings.EXTRA_APP_PACKAGE, context.packageName)
                }

                else -> {
                    ownSettings()
                }
            }

        try {
            open(screen)
        } catch (_: ActivityNotFoundException) {
            open(ownSettings())
        }
    }

    private fun open(screen: Intent) = context.startActivity(screen.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))

    private fun ownSettings() =
        Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", context.packageName, null))

    private fun canShowNotices(): Boolean =
        Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU ||
            context.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) == PackageManager.PERMISSION_GRANTED

    private companion object {
        val FULL = 0..100
        const val BYTES_IN_MEGABYTE = 1024 * 1024
        const val VOICE_SETTINGS = "com.android.settings.TTS_SETTINGS"
        val LISTENERS =
            setOf(
                AudioDeviceInfo.TYPE_BLUETOOTH_A2DP,
                AudioDeviceInfo.TYPE_BLE_HEADSET,
                AudioDeviceInfo.TYPE_BLE_SPEAKER,
                AudioDeviceInfo.TYPE_HEARING_AID,
                AudioDeviceInfo.TYPE_USB_HEADSET,
                AudioDeviceInfo.TYPE_WIRED_HEADPHONES,
                AudioDeviceInfo.TYPE_WIRED_HEADSET,
            )
    }
}
