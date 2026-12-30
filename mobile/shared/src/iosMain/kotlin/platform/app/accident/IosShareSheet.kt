package platform.app.accident

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.io.files.Path
import platform.Foundation.NSURL
import platform.UIKit.UIActivityViewController
import platform.UIKit.UIViewController
import platform.UIKit.popoverPresentationController
import platform.app.screen.findOpenScreen

class IosShareSheet(
    private val findScreen: () -> UIViewController? = ::findOpenScreen,
) : ShareSheet {
    @OptIn(ExperimentalForeignApi::class)
    override suspend fun open(
        title: String,
        text: String,
        files: List<Path>,
        type: String,
    ): Boolean =
        withContext(Dispatchers.Main) {
            val screen = findScreen() ?: return@withContext false
            val sheet = UIActivityViewController(listParts(text, files), applicationActivities = null)
            sheet.popoverPresentationController?.let {
                it.sourceView = screen.view
                it.sourceRect = screen.view.bounds
            }
            screen.presentViewController(sheet, animated = true, completion = null)
            true
        }
}

internal fun listParts(
    text: String,
    pictures: List<Path>,
): List<Any> = listOf(text) + pictures.map { NSURL.fileURLWithPath(it.toString()) }
