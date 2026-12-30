package platform.app.reporting

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Matrix
import android.media.ExifInterface
import java.io.File
import kotlin.math.max

private const val QUALITY = 85

private val turns =
    mapOf(
        ExifInterface.ORIENTATION_ROTATE_90 to 90f,
        ExifInterface.ORIENTATION_ROTATE_180 to 180f,
        ExifInterface.ORIENTATION_ROTATE_270 to 270f,
    )

internal fun shrinkPicture(
    file: File,
    longestPixels: Int,
) {
    val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
    BitmapFactory.decodeFile(file.path, bounds)
    val longest = max(bounds.outWidth, bounds.outHeight)
    if (longest <= 0) return

    val options = BitmapFactory.Options().apply { inSampleSize = findSample(longest, longestPixels) }
    val picture = BitmapFactory.decodeFile(file.path, options) ?: return
    val scale = minOf(1f, longestPixels.toFloat() / max(picture.width, picture.height))
    val change =
        Matrix().apply {
            postScale(scale, scale)
            postRotate(turns[readTurn(file)] ?: 0f)
        }
    val smaller = Bitmap.createBitmap(picture, 0, 0, picture.width, picture.height, change, true)

    file.outputStream().use { smaller.compress(Bitmap.CompressFormat.JPEG, QUALITY, it) }
}

internal fun findSample(
    longest: Int,
    wanted: Int,
): Int = generateSequence(1) { it * 2 }.takeWhile { it == 1 || longest / it >= wanted }.last()

private fun readTurn(file: File): Int =
    ExifInterface(file.path).getAttributeInt(ExifInterface.TAG_ORIENTATION, ExifInterface.ORIENTATION_NORMAL)
