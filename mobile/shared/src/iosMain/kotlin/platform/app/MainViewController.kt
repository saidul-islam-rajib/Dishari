package platform.app

import androidx.compose.ui.window.ComposeUIViewController
import io.ktor.client.engine.darwin.Darwin
import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.addressOf
import kotlinx.cinterop.usePinned
import platform.Security.SecRandomCopyBytes
import platform.Security.errSecSuccess
import platform.Security.kSecRandomDefault
import platform.UIKit.UIViewController
import platform.app.connection.PhoneSystem
import platform.app.location.IosLocationAccess
import platform.app.storage.DefaultsStorage
import platform.app.storage.KeychainStorage
import platform.app.storage.Storage

@Suppress("ktlint:standard:function-naming")
fun MainViewController(): UIViewController {
    val device = createIosDevice()
    return ComposeUIViewController { App(device) }
}

fun createIosDevice(): Device =
    Device(
        system = PhoneSystem.IPhone,
        engine = Darwin.create(),
        storage = DefaultsStorage(),
        safeStorage = KeychainStorage().also { startCleanAfterInstall(DefaultsStorage(), it::clear) },
        random = ::readRandom,
        location = IosLocationAccess(),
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

private const val INSTALLED = "installed"

@OptIn(ExperimentalForeignApi::class)
internal fun readRandom(count: Int): ByteArray =
    ByteArray(count).apply {
        usePinned { check(SecRandomCopyBytes(kSecRandomDefault, count.toULong(), it.addressOf(0)) == errSecSuccess) }
    }
