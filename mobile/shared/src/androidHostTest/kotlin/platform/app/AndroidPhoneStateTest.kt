package platform.app

import android.Manifest
import android.app.ActivityManager
import android.content.ComponentName
import android.content.Intent
import android.content.IntentFilter
import android.location.LocationManager
import android.media.AudioDeviceInfo
import android.media.AudioManager
import android.os.BatteryManager
import android.os.PowerManager
import android.provider.Settings
import kotlinx.io.files.Path
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import org.robolectric.shadows.AudioDeviceInfoBuilder
import platform.app.riding.AndroidPhoneState
import platform.app.riding.Trouble
import kotlin.test.BeforeTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue

@RunWith(RobolectricTestRunner::class)
class AndroidPhoneStateTest {
    private val app = RuntimeEnvironment.getApplication()
    private val audio = app.getSystemService(AudioManager::class.java)
    private val phone = AndroidPhoneState(app)

    @BeforeTest
    fun allow() {
        shadowOf(app).grantPermissions(Manifest.permission.POST_NOTIFICATIONS)
        audio.setStreamVolume(AudioManager.STREAM_MUSIC, 5, 0)
    }

    @Test
    fun `a phone that lets the app work has no troubles`() = assertEquals(emptySet(), phone.findTroubles())

    @Test
    fun `everything that can stop a warning is found`() {
        shadowOf(app).denyPermissions(Manifest.permission.POST_NOTIFICATIONS)
        audio.setStreamVolume(AudioManager.STREAM_MUSIC, 0, 0)
        shadowOf(app.getSystemService(LocationManager::class.java)).setLocationEnabled(false)
        shadowOf(app.getSystemService(PowerManager::class.java)).setIsPowerSaveMode(true)
        shadowOf(app.getSystemService(ActivityManager::class.java)).setBackgroundRestricted(true)
        assertEquals(
            setOf(
                Trouble.LocationOff,
                Trouble.AppStopped,
                Trouble.BatterySaving,
                Trouble.SoundOff,
                Trouble.NoNotices,
            ),
            phone.findTroubles(),
        )
    }

    @Config(sdk = [26])
    @Test
    fun `an old phone is asked only what it knows`() {
        shadowOf(app).denyPermissions(Manifest.permission.POST_NOTIFICATIONS)
        assertEquals(emptySet(), phone.findTroubles())
    }

    @Test
    fun `a helmet is named and the own speaker is not`() {
        assertNull(phone.nameListener())
        val helmet = AudioDeviceInfoBuilder.newBuilder().setType(AudioDeviceInfo.TYPE_BLUETOOTH_A2DP).build()
        shadowOf(audio).setOutputDevices(listOf(helmet))
        assertNotNull(phone.nameListener())
    }

    @Test
    fun `the battery is read only while it is used`() {
        val battery = shadowOf(app.getSystemService(BatteryManager::class.java))
        battery.setIntProperty(BatteryManager.BATTERY_PROPERTY_CAPACITY, 60)
        assertEquals(60, phone.readBattery())
        battery.setIsCharging(true)
        assertNull(phone.readBattery())
        battery.setIsCharging(false)
        battery.setIntProperty(BatteryManager.BATTERY_PROPERTY_CAPACITY, Int.MIN_VALUE)
        assertNull(phone.readBattery())
    }

    @Test
    fun `only great heat counts as too hot`() {
        val power = shadowOf(app.getSystemService(PowerManager::class.java))
        power.setCurrentThermalStatus(PowerManager.THERMAL_STATUS_MODERATE)
        assertFalse(phone.isTooHot())
        power.setCurrentThermalStatus(PowerManager.THERMAL_STATUS_SEVERE)
        assertTrue(phone.isTooHot())
    }

    @Test
    fun `free space is read also before the folder exists`() =
        assertTrue(phone.readFreeMegabytes(Path(app.filesDir.path, "not", "there")) > 0)

    @Test
    fun `each trouble opens its own settings`() {
        val screens =
            mapOf(
                Trouble.LocationOff to Settings.ACTION_LOCATION_SOURCE_SETTINGS,
                Trouble.BatterySaving to Settings.ACTION_BATTERY_SAVER_SETTINGS,
                Trouble.SoundOff to Settings.ACTION_SOUND_SETTINGS,
                Trouble.NoVoice to "com.android.settings.TTS_SETTINGS",
                Trouble.NoNotices to Settings.ACTION_APP_NOTIFICATION_SETTINGS,
                Trouble.AppStopped to Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
            )
        screens.forEach { (trouble, screen) ->
            phone.openSettings(trouble)
            assertEquals(screen, shadowOf(app).nextStartedActivity.action)
        }
    }

    @Test
    fun `a phone without that screen opens the settings of the app`() {
        shadowOf(app).checkActivities(true)
        val settings = ComponentName("settings", "settings.Own")
        val filter = IntentFilter(Settings.ACTION_APPLICATION_DETAILS_SETTINGS)
        filter.addDataScheme("package")
        filter.addCategory(Intent.CATEGORY_DEFAULT)
        shadowOf(app.packageManager).addActivityIfNotPresent(settings)
        shadowOf(app.packageManager).addIntentFilterForActivity(settings, filter)

        phone.openSettings(Trouble.NoVoice)

        assertEquals(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, shadowOf(app).nextStartedActivity.action)
    }
}
