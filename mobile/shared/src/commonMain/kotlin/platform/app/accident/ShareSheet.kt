package platform.app.accident

import kotlinx.io.files.Path

interface ShareSheet {
    suspend fun open(
        title: String,
        text: String,
        pictures: List<Path>,
    ): Boolean
}

object NoShareSheet : ShareSheet {
    override suspend fun open(
        title: String,
        text: String,
        pictures: List<Path>,
    ) = false
}
