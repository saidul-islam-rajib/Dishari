package platform.app.files

import java.security.MessageDigest

actual fun hashOf(bytes: ByteArray): ByteArray = MessageDigest.getInstance("SHA-256").digest(bytes)
