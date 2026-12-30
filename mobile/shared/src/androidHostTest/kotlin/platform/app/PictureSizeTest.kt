package platform.app

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.GraphicsMode
import platform.app.reporting.findSample
import platform.app.reporting.shrinkPicture
import java.io.File
import kotlin.test.assertEquals

@RunWith(RobolectricTestRunner::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
class PictureSizeTest {
    private fun draw(
        width: Int,
        height: Int,
    ): File =
        File.createTempFile("picture", ".jpg").apply {
            outputStream().use {
                Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888).compress(Bitmap.CompressFormat.JPEG, 90, it)
            }
        }

    private fun measure(file: File): Pair<Int, Int> =
        BitmapFactory.Options().let {
            it.inJustDecodeBounds = true
            BitmapFactory.decodeFile(file.path, it)
            it.outWidth to it.outHeight
        }

    @Test
    fun a_large_picture_gets_smaller_and_keeps_its_shape() {
        val file = draw(1600, 800)
        shrinkPicture(file, 1000)
        assertEquals(1000 to 500, measure(file))
    }

    @Test
    fun a_small_picture_keeps_its_size() {
        val file = draw(300, 200)
        shrinkPicture(file, 1000)
        assertEquals(300 to 200, measure(file))
    }

    @Test
    fun a_file_that_is_no_picture_is_left_alone() {
        val file = File.createTempFile("picture", ".jpg").apply { writeText("words") }
        shrinkPicture(file, 1000)
        assertEquals("words", file.readText())
    }

    @Test
    fun a_picture_is_never_read_smaller_than_wanted() {
        assertEquals(1, findSample(900, 1000))
        assertEquals(1, findSample(1999, 1000))
        assertEquals(2, findSample(2000, 1000))
        assertEquals(4, findSample(4080, 1000))
    }
}
