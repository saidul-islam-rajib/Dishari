package platform.app

import androidx.compose.ui.window.ComposeUIViewController
import io.ktor.client.engine.darwin.Darwin
import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.addressOf
import kotlinx.cinterop.usePinned
import kotlinx.io.files.Path
import platform.CoreMotion.CMMotionManager
import platform.Foundation.NSApplicationSupportDirectory
import platform.Foundation.NSSearchPathForDirectoriesInDomains
import platform.Foundation.NSUserDomainMask
import platform.Security.SecRandomCopyBytes
import platform.Security.errSecSuccess
import platform.Security.kSecRandomDefault
import platform.UIKit.UIViewController
import platform.app.connection.PhoneSystem
import platform.app.location.IosLocationAccess
import platform.app.maps.IosMapAdapter
import platform.app.maps.IosMapMaker
import platform.app.storage.DefaultsStorage
import platform.app.storage.FileStorage
import platform.app.storage.KeychainStorage
import platform.app.storage.Storage
import platform.app.support.PhonePart

@Suppress("ktlint:standard:function-naming")
fun MainViewController(maps: IosMapMaker): UIViewController {
    val device = createIosDevice(maps)
    return ComposeUIViewController { App(device) }
}

fun createIosDevice(maps: IosMapMaker): Device =
    Device(
        system = PhoneSystem.IPhone,
        engine = Darwin.create(),
        storage = DefaultsStorage(),
        safeStorage = KeychainStorage().also { startCleanAfterInstall(DefaultsStorage(), it::clear) },
        mapStorage = FileStorage(Path(findSupportFolder(), "map")),
        random = ::readRandom,
        location = IosLocationAccess(),
        maps = mapOf("google" to IosMapAdapter(maps)),
        missingParts = if (CMMotionManager().deviceMotionAvailable) emptySet() else setOf(PhonePart.Motion),
    )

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
