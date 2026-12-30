package platform.app

import kotlinx.coroutines.runBlocking
import platform.app.account.IosPhoneLock
import platform.app.account.Signature
import platform.app.account.describePublicKey
import platform.app.account.toBytes
import platform.app.signals.toData
import kotlin.test.Test
import kotlin.test.assertContentEquals
import kotlin.test.assertEquals

class IosPhoneLockTest {
    @Test
    fun a_missing_key_is_named() =
        runBlocking {
            val lock = IosPhoneLock("invented")
            lock.removeKey()
            assertEquals(Signature.KeyGone, lock.sign(byteArrayOf(1), "Open"))
        }

    @Test
    fun the_public_key_is_written_the_way_the_server_reads_it() {
        val point = byteArrayOf(4) + ByteArray(64) { it.toByte() }
        val written = describePublicKey(point)
        assertEquals(91, written.size)
        assertEquals(written.size - 2, written[1].toInt())
        assertContentEquals(point, written.copyOfRange(26, written.size))
    }

    @Test
    fun bytes_survive_the_way_to_the_phone_and_back() =
        assertContentEquals(byteArrayOf(1, -1, 0), byteArrayOf(1, -1, 0).toData().toBytes())
}
