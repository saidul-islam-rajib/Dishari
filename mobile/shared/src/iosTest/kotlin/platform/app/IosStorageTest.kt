package platform.app

import platform.app.storage.DefaultsStorage
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull

class IosStorageTest {
    @Test
    fun values_are_written_replaced_and_removed() {
        val storage = DefaultsStorage()
        storage.write("test", "one")
        storage.write("test", "two")
        assertEquals("two", storage.read("test"))
        storage.write("test", null)
        assertNull(storage.read("test"))
    }

    @Test
    fun only_a_new_install_clears_the_safe_storage() {
        val storage = MemoryStorage()
        var cleared = 0
        repeat(2) { startCleanAfterInstall(storage) { cleared++ } }
        assertEquals(1, cleared)
    }

    @Test
    fun random_bytes_have_the_asked_length() = assertEquals(32, readRandom(32).size)
}
