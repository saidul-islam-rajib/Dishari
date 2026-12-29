package platform.app

import android.app.Service
import android.content.BroadcastReceiver
import android.content.pm.PackageManager
import android.os.Vibrator
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import platform.app.connection.PhoneSystem
import platform.app.riding.AndroidRideBackground
import platform.app.storage.EncryptedStorage
import platform.app.storage.MemoryStorage
import platform.app.support.PhonePart
import java.io.File
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotEquals
import kotlin.test.assertNull

class AndroidStorageTest : ScreenTest() {
    private fun key(): SecretKey = KeyGenerator.getInstance("AES").apply { init(256) }.generateKey()

    @Test
    fun encrypted_values_open_only_with_the_key_and_under_their_name() {
        val key = key()
        val inner = MemoryStorage()
        val storage = EncryptedStorage(inner) { key }

        storage.write("a", "হ্যালো")
        val closed = inner.read("a")!!
        assertFalse("হ্যালো" in closed)
        assertEquals("হ্যালো", storage.read("a"))

        storage.write("a", "হ্যালো")
        assertNotEquals(closed, inner.read("a"))

        inner.write("b", closed)
        assertNull(storage.read("b"))
        assertNull(EncryptedStorage(inner, ::key).read("a"))
        listOf("", "x", "AAAA").forEach {
            inner.write("a", it)
            assertNull(storage.read("a"))
        }
        storage.write("a", null)
        assertNull(inner.read("a"))
    }

    @Test
    fun missing_parts_are_found() {
        val context = RuntimeEnvironment.getApplication()
        val features = shadowOf(context.packageManager)
        val names =
            listOf(
                PackageManager.FEATURE_LOCATION_GPS,
                PackageManager.FEATURE_SENSOR_ACCELEROMETER,
                PackageManager.FEATURE_SENSOR_GYROSCOPE,
            )
        val vibrator = shadowOf(context.getSystemService(Vibrator::class.java))

        names.forEach { features.setSystemFeature(it, false) }
        vibrator.setHasVibrator(false)
        assertEquals(PhonePart.entries.toSet(), findMissingParts(context))

        names.forEach { features.setSystemFeature(it, true) }
        vibrator.setHasVibrator(true)
        assertEquals(emptySet(), findMissingParts(context))
    }

    @Test
    fun the_phone_keeps_secrets_out_of_its_copies() {
        val context = RuntimeEnvironment.getApplication()
        val key = key()
        val device =
            createAndroidDevice(
                context,
                AndroidRideBackground(context, Service::class.java, BroadcastReceiver::class.java),
            ) { key }

        device.safeStorage.write("install", "secret")

        assertEquals("secret", device.safeStorage.read("install"))
        assertEquals(PhoneSystem.Android, device.system)
        assertEquals(32, device.random.next(32).size)
        assertFalse(File(context.noBackupFilesDir, "safe/install.json").readText().contains("secret"))
        assertFalse(File(context.filesDir, "saved/install.json").exists())
    }
}
