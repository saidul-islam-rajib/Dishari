package platform.app.accident

import kotlinx.io.files.Path

const val PICTURE_FILES = "image/*"

interface ShareSheet {
    suspend fun open(
        title: String,
        text: String,
        files: List<Path>,
        type: String = PICTURE_FILES,
    ): Boolean
}

object NoShareSheet : ShareSheet {
    override suspend fun open(
        title: String,
        text: String,
        files: List<Path>,
        type: String,
    ) = false
}
