package platform.app.storage

import kotlinx.cinterop.BetaInteropApi
import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.alloc
import kotlinx.cinterop.memScoped
import kotlinx.cinterop.ptr
import kotlinx.cinterop.value
import platform.CoreFoundation.CFDictionaryAddValue
import platform.CoreFoundation.CFDictionaryCreateMutable
import platform.CoreFoundation.CFMutableDictionaryRef
import platform.CoreFoundation.CFRelease
import platform.CoreFoundation.CFTypeRefVar
import platform.CoreFoundation.kCFBooleanTrue
import platform.CoreFoundation.kCFTypeDictionaryKeyCallBacks
import platform.CoreFoundation.kCFTypeDictionaryValueCallBacks
import platform.Foundation.CFBridgingRelease
import platform.Foundation.CFBridgingRetain
import platform.Foundation.NSBundle
import platform.Foundation.NSData
import platform.Foundation.NSString
import platform.Foundation.NSUTF8StringEncoding
import platform.Foundation.NSUserDefaults
import platform.Foundation.create
import platform.Foundation.dataUsingEncoding
import platform.Security.SecItemAdd
import platform.Security.SecItemCopyMatching
import platform.Security.SecItemDelete
import platform.Security.errSecSuccess
import platform.Security.kSecAttrAccessible
import platform.Security.kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
import platform.Security.kSecAttrAccount
import platform.Security.kSecAttrService
import platform.Security.kSecClass
import platform.Security.kSecClassGenericPassword
import platform.Security.kSecReturnData
import platform.Security.kSecValueData

class DefaultsStorage(
    private val defaults: NSUserDefaults = NSUserDefaults.standardUserDefaults,
) : Storage {
    override fun read(name: String): String? = defaults.stringForKey(name)

    override fun write(
        name: String,
        value: String?,
    ) {
        if (value == null) defaults.removeObjectForKey(name) else defaults.setObject(value, name)
    }
}

@OptIn(ExperimentalForeignApi::class, BetaInteropApi::class)
class KeychainStorage(
    private val service: String = NSBundle.mainBundle.bundleIdentifier.orEmpty(),
) : Storage {
    override fun read(name: String): String? =
        memScoped {
            val found = alloc<CFTypeRefVar>()
            val status =
                useQuery(name) { query ->
                    CFDictionaryAddValue(query, kSecReturnData, kCFBooleanTrue)
                    SecItemCopyMatching(query, found.ptr)
                }
            val data = if (status == errSecSuccess) CFBridgingRelease(found.value) as? NSData else null
            data?.let { NSString.create(it, NSUTF8StringEncoding)?.toString() }
        }

    override fun write(
        name: String,
        value: String?,
    ) {
        useQuery(name) { SecItemDelete(it) }
        val data = value?.let { NSString.create(string = it).dataUsingEncoding(NSUTF8StringEncoding) } ?: return
        val status =
            useQuery(name) { query ->
                val held = CFBridgingRetain(data)
                CFDictionaryAddValue(query, kSecValueData, held)
                CFDictionaryAddValue(query, kSecAttrAccessible, kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly)
                CFRelease(held)
                SecItemAdd(query, null)
            }
        check(status == errSecSuccess) { "The keychain answered $status." }
    }

    fun clear() {
        useQuery(null) { SecItemDelete(it) }
    }

    private fun useQuery(
        name: String?,
        use: (CFMutableDictionaryRef?) -> Int,
    ): Int {
        val query =
            CFDictionaryCreateMutable(null, 0, kCFTypeDictionaryKeyCallBacks.ptr, kCFTypeDictionaryValueCallBacks.ptr)
        val owner = CFBridgingRetain(service)
        CFDictionaryAddValue(query, kSecClass, kSecClassGenericPassword)
        name?.let {
            val account = CFBridgingRetain(it)
            CFDictionaryAddValue(query, kSecAttrAccount, account)
            CFRelease(account)
        }
        CFDictionaryAddValue(query, kSecAttrService, owner)
        CFRelease(owner)
        val status = use(query)
        CFRelease(query)
        return status
    }
}
