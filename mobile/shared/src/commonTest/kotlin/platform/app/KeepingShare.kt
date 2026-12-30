package platform.app

import kotlinx.io.buffered
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.readString
import platform.app.accident.ShareSheet

class KeepingShare(
    private val opens: Boolean,
) : ShareSheet {
    val files = mutableListOf<Pair<String, String>>()

    override suspend fun open(
        title: String,
        text: String,
        files: List<Path>,
        type: String,
    ): Boolean {
        this.files += type to SystemFileSystem.source(files.single()).buffered().use { it.readString() }
        return opens
    }
}
