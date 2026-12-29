package platform.app

import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.storage.FileStorage
import kotlin.random.Random
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFails
import kotlin.test.assertNull

class FileStorageTest {
    private val folder = Path(SystemTemporaryDirectory, "files-${Random.nextLong()}", "inner")

    @AfterTest
    fun clean() {
        if (SystemFileSystem.exists(folder)) {
            SystemFileSystem.list(folder).forEach { SystemFileSystem.delete(it) }
        }
        listOfNotNull(folder, folder.parent).forEach { SystemFileSystem.delete(it, mustExist = false) }
    }

    @Test
    fun files_are_written_replaced_and_removed() {
        val storage = FileStorage(folder)
        assertNull(storage.read("a"))
        storage.write("a", null)
        storage.write("a", "one")
        storage.write("a", "দুই")
        assertEquals("দুই", FileStorage(folder).read("a"))
        assertEquals(listOf("a.json"), SystemFileSystem.list(folder).map { it.name })
        storage.write("a", null)
        assertNull(storage.read("a"))
    }

    @Test
    fun a_failed_write_keeps_the_old_value_and_leaves_nothing_behind() {
        val storage = FileStorage(folder)
        storage.write("a", "old")
        val blocked = Path(folder, "b.json")
        SystemFileSystem.createDirectories(Path(blocked, "full"))

        assertFails { storage.write("b", "new") }

        assertEquals("old", storage.read("a"))
        assertEquals(setOf("a.json", "b.json"), SystemFileSystem.list(folder).map { it.name }.toSet())
        SystemFileSystem.delete(Path(blocked, "full"))
    }
}
