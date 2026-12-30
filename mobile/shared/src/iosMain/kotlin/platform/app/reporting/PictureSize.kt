package platform.app.reporting

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.useContents
import platform.CoreGraphics.CGRectMake
import platform.CoreGraphics.CGSizeMake
import platform.Foundation.writeToFile
import platform.UIKit.UIGraphicsImageRenderer
import platform.UIKit.UIGraphicsImageRendererFormat
import platform.UIKit.UIImage
import platform.UIKit.UIImageJPEGRepresentation
import kotlin.math.max

private const val SENT_QUALITY = 0.85

@OptIn(ExperimentalForeignApi::class)
internal fun shrinkPicture(
    path: String,
    longestPixels: Int,
) {
    val picture = UIImage.imageWithContentsOfFile(path) ?: return
    val (width, height) = picture.size.useContents { width * picture.scale to height * picture.scale }
    val scale = minOf(1.0, longestPixels / max(width, height))
    val format = UIGraphicsImageRendererFormat.defaultFormat().apply { this.scale = 1.0 }
    val renderer = UIGraphicsImageRenderer(CGSizeMake(width * scale, height * scale), format)
    val smaller =
        renderer.imageWithActions { picture.drawInRect(CGRectMake(0.0, 0.0, width * scale, height * scale)) }

    UIImageJPEGRepresentation(smaller, SENT_QUALITY)?.writeToFile(path, atomically = true)
}
