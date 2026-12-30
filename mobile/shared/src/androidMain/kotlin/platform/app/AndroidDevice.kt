package platform.app

import android.content.Context
import android.os.Build
import android.os.SystemClock
import io.ktor.client.engine.okhttp.OkHttp
import kotlinx.io.files.Path
import platform.app.accident.AndroidShareSheet
import platform.app.account.AndroidPhoneLock
import platform.app.collecting.AndroidFilmCamera
import platform.app.collecting.AndroidMotion
import platform.app.collecting.RideShelf
import platform.app.connection.AndroidNetworkWatch
import platform.app.connection.PhoneSystem
import platform.app.emergency.AndroidSms
import platform.app.emergency.AndroidVolumeKeys
import platform.app.location.AndroidLocationAccess
import platform.app.location.AndroidLocationSource
import platform.app.maps.GoogleMapAdapter
import platform.app.reporting.AndroidCamera
import platform.app.reporting.LaterSending
import platform.app.reporting.NoLaterSending
import platform.app.reporting.ShotFolder
import platform.app.riding.AndroidPhoneState
import platform.app.riding.AndroidRideBackground
import platform.app.signals.AndroidVibration
import platform.app.signals.AndroidVoice
import platform.app.storage.EncryptedStorage
import platform.app.storage.FileStorage
import platform.app.storage.PhoneKey
import java.io.File
import java.security.SecureRandom
import java.util.Locale
import javax.crypto.SecretKey
import kotlin.time.Duration.Companion.nanoseconds

fun createAndroidDevice(
    context: Context,
    background: AndroidRideBackground,
    laterSending: LaterSending = NoLaterSending,
    readKey: () -> SecretKey = PhoneKey::read,
): Device {
    val random = SecureRandom()

    return Device(
        system = PhoneSystem.Android,
        model = nameModel(Build.MANUFACTURER, Build.MODEL),
        engine = OkHttp.create(),
        storage = filesIn(context.filesDir, "saved"),
        safeStorage = EncryptedStorage(filesIn(context.noBackupFilesDir, "safe"), readKey),
        mapStorage = filesIn(context.noBackupFilesDir, "map"),
        random = { count -> ByteArray(count).also(random::nextBytes) },
        location = AndroidLocationAccess(context),
        locations = AndroidLocationSource(context),
        background = background,
        voice = AndroidVoice(context),
        vibration = AndroidVibration(context),
        phone = AndroidPhoneState(context),
        camera = AndroidCamera(context),
        shots = ShotFolder(Path(File(context.filesDir, "reports").path)),
        filmCamera = AndroidFilmCamera(context),
        motion = AndroidMotion(context),
        volumeKeys = AndroidVolumeKeys(),
        lock = AndroidPhoneLock(context),
        shelf = RideShelf(Path(File(context.noBackupFilesDir, "rides").path)),
        accidents = ShotFolder(Path(File(context.filesDir, "accidents").path)),
        papers = ShotFolder(Path(File(context.filesDir, "papers").path)),
        ownData = ShotFolder(Path(File(context.cacheDir, "own-data").path)),
        share = AndroidShareSheet(context),
        sms = AndroidSms(context),
        network = AndroidNetworkWatch(context),
        laterSending = laterSending,
        askForNotices = background::askForNotices,
        phoneLanguage = { Locale.getDefault().language },
        maps = mapOf("google" to GoogleMapAdapter(context)),
        missingParts = findMissingParts(context),
        elapsed = { SystemClock.elapsedRealtimeNanos().nanoseconds },
    )
}

private fun filesIn(
    folder: File,
    name: String,
) = FileStorage(Path(File(folder, name).path))
