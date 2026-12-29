package platform.app.files

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.addressOf
import kotlinx.cinterop.convert
import kotlinx.cinterop.usePinned
import platform.CoreCrypto.CC_SHA256
import platform.CoreCrypto.CC_SHA256_DIGEST_LENGTH

@OptIn(ExperimentalForeignApi::class)
actual fun hashOf(bytes: ByteArray): ByteArray {
    val hash = UByteArray(CC_SHA256_DIGEST_LENGTH)
    val readable = bytes.ifEmpty { ByteArray(1) }
    readable.usePinned { from ->
        hash.usePinned { to -> CC_SHA256(from.addressOf(0), bytes.size.convert(), to.addressOf(0)) }
    }
    return hash.toByteArray()
}

private inline fun ByteArray.ifEmpty(other: () -> ByteArray) = if (isEmpty()) other() else this
