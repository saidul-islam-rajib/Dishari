package platform.app.account

import kotlinx.cinterop.BetaInteropApi
import kotlinx.cinterop.CPointed
import kotlinx.cinterop.CPointer
import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.addressOf
import kotlinx.cinterop.alloc
import kotlinx.cinterop.interpretCPointer
import kotlinx.cinterop.memScoped
import kotlinx.cinterop.ptr
import kotlinx.cinterop.usePinned
import kotlinx.cinterop.value
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import platform.CoreFoundation.CFDictionaryAddValue
import platform.CoreFoundation.CFDictionaryCreateMutable
import platform.CoreFoundation.CFMutableDictionaryRef
import platform.CoreFoundation.CFRelease
import platform.CoreFoundation.CFStringRef
import platform.CoreFoundation.CFTypeRef
import platform.CoreFoundation.CFTypeRefVar
import platform.CoreFoundation.kCFBooleanTrue
import platform.CoreFoundation.kCFTypeDictionaryKeyCallBacks
import platform.CoreFoundation.kCFTypeDictionaryValueCallBacks
import platform.Foundation.CFBridgingRelease
import platform.Foundation.CFBridgingRetain
import platform.Foundation.NSBundle
import platform.Foundation.NSData
import platform.Foundation.NSNumber
import platform.Foundation.NSString
import platform.Foundation.NSUTF8StringEncoding
import platform.Foundation.create
import platform.Foundation.dataUsingEncoding
import platform.Foundation.numberWithInt
import platform.LocalAuthentication.LAContext
import platform.LocalAuthentication.LAPolicyDeviceOwnerAuthentication
import platform.Security.SecAccessControlCreateWithFlags
import platform.Security.SecItemCopyMatching
import platform.Security.SecItemDelete
import platform.Security.SecKeyCopyExternalRepresentation
import platform.Security.SecKeyCopyPublicKey
import platform.Security.SecKeyCreateRandomKey
import platform.Security.SecKeyCreateSignature
import platform.Security.SecKeyRef
import platform.Security.errSecSuccess
import platform.Security.kSecAccessControlPrivateKeyUsage
import platform.Security.kSecAccessControlUserPresence
import platform.Security.kSecAttrAccessControl
import platform.Security.kSecAttrAccessibleWhenPasscodeSetThisDeviceOnly
import platform.Security.kSecAttrApplicationTag
import platform.Security.kSecAttrIsPermanent
import platform.Security.kSecAttrKeySizeInBits
import platform.Security.kSecAttrKeyType
import platform.Security.kSecAttrKeyTypeECSECPrimeRandom
import platform.Security.kSecAttrTokenID
import platform.Security.kSecAttrTokenIDSecureEnclave
import platform.Security.kSecClass
import platform.Security.kSecClassKey
import platform.Security.kSecKeyAlgorithmECDSASignatureMessageX962SHA256
import platform.Security.kSecPrivateKeyAttrs
import platform.Security.kSecReturnRef
import platform.Security.kSecUseAuthenticationContext
import platform.app.signals.toData
import platform.posix.memcpy

private const val KEY_BITS = 256
private const val POINT_HEADER = "3059301306072a8648ce3d020106082a8648ce3d030107034200"

@OptIn(ExperimentalStdlibApi::class)
internal fun describePublicKey(point: ByteArray): ByteArray = POINT_HEADER.hexToByteArray() + point

@OptIn(ExperimentalForeignApi::class, BetaInteropApi::class)
class IosPhoneLock(
    private val name: String = "${NSBundle.mainBundle.bundleIdentifier.orEmpty()}.quick-sign-in",
) : PhoneLock {
    override val state: LockState
        get() =
            if (LAContext().canEvaluatePolicy(LAPolicyDeviceOwnerAuthentication, null)) {
                LockState.Ready
            } else {
                LockState.NoLock
            }

    override fun createKey(): ByteArray? {
        removeKey()
        val access =
            SecAccessControlCreateWithFlags(
                null,
                kSecAttrAccessibleWhenPasscodeSetThisDeviceOnly,
                kSecAccessControlPrivateKeyUsage or kSecAccessControlUserPresence,
                null,
            ) ?: return null
        val secret = createQuery()
        CFDictionaryAddValue(secret, kSecAttrIsPermanent, kCFBooleanTrue)
        CFDictionaryAddValue(secret, kSecAttrAccessControl, access)
        secret.add(kSecAttrApplicationTag, readTag())
        val wanted = createQuery()
        CFDictionaryAddValue(wanted, kSecAttrKeyType, kSecAttrKeyTypeECSECPrimeRandom)
        CFDictionaryAddValue(wanted, kSecAttrTokenID, kSecAttrTokenIDSecureEnclave)
        CFDictionaryAddValue(wanted, kSecPrivateKeyAttrs, secret)
        wanted.add(kSecAttrKeySizeInBits, NSNumber.numberWithInt(KEY_BITS))
        val key = SecKeyCreateRandomKey(wanted, null)
        listOf(access, secret, wanted).forEach(::CFRelease)
        return key?.let(::readPublicKey)
    }

    override suspend fun sign(
        question: ByteArray,
        reason: String,
    ): Signature =
        withContext(Dispatchers.Default) {
            val key = findKey(reason) ?: return@withContext Signature.KeyGone
            val held = CFBridgingRetain(question.toData())
            val made =
                SecKeyCreateSignature(
                    key,
                    kSecKeyAlgorithmECDSASignatureMessageX962SHA256,
                    held?.let { interpret(it) },
                    null,
                )
            CFRelease(held)
            CFRelease(key)
            (CFBridgingRelease(made) as? NSData)?.let { Signature.Given(it.toBytes()) } ?: Signature.Stopped
        }

    override fun removeKey() {
        val query = createFinder()
        SecItemDelete(query)
        CFRelease(query)
    }

    private fun readPublicKey(key: SecKeyRef): ByteArray? {
        val open = SecKeyCopyPublicKey(key)
        val point = open?.let { CFBridgingRelease(SecKeyCopyExternalRepresentation(it, null)) as? NSData }
        open?.let(::CFRelease)
        CFRelease(key)
        return point?.let { describePublicKey(it.toBytes()) }
    }

    private fun findKey(reason: String): SecKeyRef? =
        memScoped {
            val query = createFinder()
            CFDictionaryAddValue(query, kSecReturnRef, kCFBooleanTrue)
            query.add(kSecUseAuthenticationContext, LAContext().apply { localizedReason = reason })
            val found = alloc<CFTypeRefVar>()
            val status = SecItemCopyMatching(query, found.ptr)
            CFRelease(query)
            if (status == errSecSuccess) found.value?.let { interpret(it) } else null
        }

    private fun createFinder(): CFMutableDictionaryRef? =
        createQuery().also {
            CFDictionaryAddValue(it, kSecClass, kSecClassKey)
            it.add(kSecAttrApplicationTag, readTag())
        }

    private fun createQuery(): CFMutableDictionaryRef? =
        CFDictionaryCreateMutable(null, 0, kCFTypeDictionaryKeyCallBacks.ptr, kCFTypeDictionaryValueCallBacks.ptr)

    private fun readTag(): NSData? = NSString.create(string = name).dataUsingEncoding(NSUTF8StringEncoding)

    private fun CFMutableDictionaryRef?.add(
        key: CFStringRef?,
        value: Any?,
    ) {
        val held: CFTypeRef? = CFBridgingRetain(value)
        CFDictionaryAddValue(this, key, held)
        CFRelease(held)
    }

    private fun <T : CPointed> interpret(pointer: CFTypeRef): CPointer<T>? = interpretCPointer(pointer.rawValue)
}

@OptIn(ExperimentalForeignApi::class)
internal fun NSData.toBytes(): ByteArray =
    ByteArray(length.toInt()).also { bytes ->
        if (bytes.isNotEmpty()) bytes.usePinned { memcpy(it.addressOf(0), this.bytes, length) }
    }
