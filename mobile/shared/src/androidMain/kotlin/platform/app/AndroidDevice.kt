package platform.app

import android.content.Context
import io.ktor.client.engine.okhttp.OkHttp
import kotlinx.io.files.Path
import platform.app.connection.PhoneSystem
import platform.app.location.AndroidLocationAccess
import platform.app.maps.GoogleMapAdapter
import platform.app.storage.EncryptedStorage
import platform.app.storage.FileStorage
import platform.app.storage.PhoneKey
import java.io.File
import java.security.SecureRandom
import javax.crypto.SecretKey

fun createAndroidDevice(
    context: Context,
    readKey: () -> SecretKey = PhoneKey::read,
): Device {
    val random = SecureRandom()

    return Device(
        system = PhoneSystem.Android,
        engine = OkHttp.create(),
        storage = filesIn(context.filesDir, "saved"),
        safeStorage = EncryptedStorage(filesIn(context.noBackupFilesDir, "safe"), readKey),
        mapStorage = filesIn(context.noBackupFilesDir, "map"),
        random = { count -> ByteArray(count).also(random::nextBytes) },
        location = AndroidLocationAccess(context),
        maps = mapOf("google" to GoogleMapAdapter(context)),
        missingParts = findMissingParts(context),
    )
}

private fun filesIn(
    folder: File,
    name: String,
) = FileStorage(Path(File(folder, name).path))
