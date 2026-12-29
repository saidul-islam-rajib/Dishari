package platform.app.files

expect fun hashOf(bytes: ByteArray): ByteArray

fun fingerprintOf(bytes: ByteArray): String = hashOf(bytes).toHexString()

fun fingerprintOfParts(parts: List<String>): String =
    fingerprintOf(parts.fold(ByteArray(0)) { all, part -> all + part.hexToByteArray() })
