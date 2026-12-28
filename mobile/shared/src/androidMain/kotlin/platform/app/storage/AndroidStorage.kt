package platform.app.storage

import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import java.io.File
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec
import kotlin.io.encoding.Base64

class FileStorage(
    private val folder: File,
) : Storage {
    override fun read(name: String): String? = place(name).takeIf(File::isFile)?.readText()

    override fun write(
        name: String,
        value: String?,
    ) {
        if (value == null) {
            place(name).delete()
            return
        }

        folder.mkdirs()
        val next = File(folder, "$name.next")
        next.writeText(value)
        check(next.renameTo(place(name)))
    }

    private fun place(name: String) = File(folder, "$name.json")
}

class EncryptedStorage(
    private val inner: Storage,
    private val readKey: () -> SecretKey,
) : Storage {
    override fun read(name: String): String? {
        val text = inner.read(name) ?: return null
        return runCatching { open(name, Base64.decode(text)) }.getOrNull()
    }

    override fun write(
        name: String,
        value: String?,
    ) = inner.write(name, value?.let { Base64.encode(close(name, it)) })

    private fun close(
        name: String,
        value: String,
    ): ByteArray {
        val cipher = Cipher.getInstance(CIPHER)
        cipher.init(Cipher.ENCRYPT_MODE, readKey())
        cipher.updateAAD(name.encodeToByteArray())
        return cipher.iv + cipher.doFinal(value.encodeToByteArray())
    }

    private fun open(
        name: String,
        closed: ByteArray,
    ): String {
        val cipher = Cipher.getInstance(CIPHER)
        cipher.init(Cipher.DECRYPT_MODE, readKey(), GCMParameterSpec(TAG_BITS, closed, 0, START_BYTES))
        cipher.updateAAD(name.encodeToByteArray())
        return cipher.doFinal(closed, START_BYTES, closed.size - START_BYTES).decodeToString()
    }

    private companion object {
        const val CIPHER = "AES/GCM/NoPadding"
        const val TAG_BITS = 128
        const val START_BYTES = 12
    }
}

object PhoneKey {
    private const val STORE = "AndroidKeyStore"
    private const val NAME = "storage"

    fun read(): SecretKey {
        val store = KeyStore.getInstance(STORE).apply { load(null) }
        return store.getKey(NAME, null) as? SecretKey ?: create()
    }

    private fun create(): SecretKey {
        val purposes = KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT
        val rules =
            KeyGenParameterSpec
                .Builder(NAME, purposes)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .build()
        return KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, STORE).apply { init(rules) }.generateKey()
    }
}
