package platform.app

import androidx.compose.ui.window.ComposeUIViewController
import io.ktor.client.engine.darwin.Darwin
import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.addressOf
import kotlinx.cinterop.usePinned
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.io.files.Path
import kotlinx.io.files.SystemTemporaryDirectory
import platform.CoreMotion.CMMotionManager
import platform.Foundation.NSApplicationSupportDirectory
import platform.Foundation.NSLocale
import platform.Foundation.NSNotificationCenter
import platform.Foundation.NSOperationQueue
import platform.Foundation.NSSearchPathForDirectoriesInDomains
import platform.Foundation.NSUserDomainMask
import platform.Foundation.currentLocale
import platform.Foundation.languageCode
import platform.Security.SecRandomCopyBytes
import platform.Security.errSecSuccess
import platform.Security.kSecRandomDefault
import platform.UIKit.UIApplicationDidBecomeActiveNotification
import platform.UIKit.UIViewController
import platform.app.accident.IosShareSheet
import platform.app.account.IosPhoneLock
import platform.app.collecting.IosFilmCamera
import platform.app.collecting.IosMotion
import platform.app.collecting.RideShelf
import platform.app.connection.IosNetworkWatch
import platform.app.connection.PhoneSystem
import platform.app.emergency.IosSms
import platform.app.location.IosLocationAccess
import platform.app.location.IosLocationSource
import platform.app.location.readUpTime
import platform.app.maps.IosMapAdapter
import platform.app.maps.IosMapMaker
import platform.app.reporting.IosCamera
import platform.app.reporting.IosLaterSending
import platform.app.reporting.SendRun
import platform.app.reporting.ShotFolder
import platform.app.riding.IosPhoneState
import platform.app.riding.IosRideBackground
import platform.app.riding.RideRun
import platform.app.signals.IosNotices
import platform.app.signals.IosVibration
import platform.app.signals.IosVoice
import platform.app.storage.DefaultsStorage
import platform.app.storage.FileStorage
import platform.app.storage.KeychainStorage
import platform.app.storage.Storage
import platform.app.support.PhonePart
import platform.app.texts.Texts
import platform.app.texts.readTexts

class PhoneApp(
    maps: IosMapMaker,
) {
    private val notices = IosNotices(::readTexts)
    private val device = createIosDevice(maps, notices)

    init {
        refresh()
        NSNotificationCenter.defaultCenter.addObserverForName(
            UIApplicationDidBecomeActiveNotification,
            null,
            NSOperationQueue.mainQueue,
        ) { refresh() }
    }

    fun createScreen(): UIViewController = ComposeUIViewController { App(device) }

    private suspend fun readTexts(): Texts = device.files.readTexts(device.chooseLanguage(device.open().languages.keys))

    private fun refresh() {
        notices.refresh()
        device.location.refresh()
        device.background.refresh()
        device.prepareRide()
    }
}

fun createIosDevice(
    maps: IosMapMaker,
    notices: IosNotices,
): Device {
    lateinit var device: Device
    val storage = DefaultsStorage()
    val location = IosLocationAccess()
    val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    val laterSending = IosLaterSending(SendRun(scope) { device.open() }).also { it.prepare() }
    val run = RideRun(scope, notices::write) { device.open() }

    device =
        Device(
            system = PhoneSystem.IPhone,
            model = readModel(),
            engine = Darwin.create(),
            storage = storage,
            safeStorage = KeychainStorage().also { startCleanAfterInstall(storage, it::clear) },
            mapStorage = FileStorage(Path(findSupportFolder(), "map")),
            random = ::readRandom,
            location = location,
            locations = IosLocationSource(),
            background = IosRideBackground(storage, run, location::openPhoneSettings),
            voice = IosVoice(),
            vibration = IosVibration(scope),
            phone = IosPhoneState({ notices.isAllowed }, location::openPhoneSettings),
            camera = IosCamera(),
            shots = ShotFolder(Path(findSupportFolder(), "reports")),
            filmCamera = IosFilmCamera(),
            motion = IosMotion(),
            lock = IosPhoneLock(),
            shelf = RideShelf(Path(findSupportFolder(), "rides")),
            accidents = ShotFolder(Path(findSupportFolder(), "accidents")),
            papers = ShotFolder(Path(findSupportFolder(), "papers")),
            ownData = ShotFolder(Path(SystemTemporaryDirectory, "own-data")),
            share = IosShareSheet(),
            sms = IosSms(),
            network = IosNetworkWatch(),
            laterSending = laterSending,
            askForNotices = notices::ask,
            phoneLanguage = { NSLocale.currentLocale.languageCode },
            maps = mapOf("google" to IosMapAdapter(maps)),
            missingParts = if (CMMotionManager().deviceMotionAvailable) emptySet() else setOf(PhonePart.Motion),
            elapsed = ::readUpTime,
        )
    return device
}

internal fun startCleanAfterInstall(
    storage: Storage,
    clear: () -> Unit,
) {
    if (storage.read(INSTALLED) == null) {
        clear()
        storage.write(INSTALLED, INSTALLED)
    }
}

internal fun findSupportFolder(): String =
    NSSearchPathForDirectoriesInDomains(NSApplicationSupportDirectory, NSUserDomainMask, true).first() as String

private const val INSTALLED = "installed"

@OptIn(ExperimentalForeignApi::class)
internal fun readRandom(count: Int): ByteArray =
    ByteArray(count).apply {
        usePinned { check(SecRandomCopyBytes(kSecRandomDefault, count.toULong(), it.addressOf(0)) == errSecSuccess) }
    }
