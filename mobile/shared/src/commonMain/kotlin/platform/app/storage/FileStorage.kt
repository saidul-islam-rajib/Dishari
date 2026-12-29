package platform.app.storage

import kotlinx.io.buffered
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.readString
import kotlinx.io.writeString

class FileStorage(
    private val folder: Path,
) : Storage {
    override fun read(name: String): String? =
        place(name)
            .takeIf(SystemFileSystem::exists)
            ?.let { path -> SystemFileSystem.source(path).buffered().use { it.readString() } }

    override fun write(
        name: String,
        value: String?,
    ) {
        if (value == null) {
            SystemFileSystem.delete(place(name), mustExist = false)
            return
        }

        SystemFileSystem.createDirectories(folder)
        val next = Path(folder, "$name.next")

        try {
            SystemFileSystem.sink(next).buffered().use { it.writeString(value) }
            SystemFileSystem.atomicMove(next, place(name))
        } finally {
            SystemFileSystem.delete(next, mustExist = false)
        }
    }

    private fun place(name: String) = Path(folder, "$name.json")
}
