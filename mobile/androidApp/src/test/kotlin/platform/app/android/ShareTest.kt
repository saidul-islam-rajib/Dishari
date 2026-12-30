package platform.app.android

import android.content.Intent
import android.net.Uri
import androidx.core.content.FileProvider
import kotlinx.coroutines.runBlocking
import kotlinx.io.files.Path
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import platform.app.accident.AndroidShareSheet
import java.io.File

@Suppress("DEPRECATION")
@RunWith(RobolectricTestRunner::class)
class ShareTest {
    private val app = RuntimeEnvironment.getApplication()
    private val sheet = AndroidShareSheet(app)

    @Before
    fun open() {
        val known = FileProvider::class.java.getDeclaredField("sCache").apply { isAccessible = true }
        (known.get(null) as MutableMap<*, *>).clear()
    }

    private fun share(vararg pictures: String): Intent {
        val paths = pictures.map { Path(File(app.filesDir, "accidents/$it").path) }
        assertTrue(runBlocking { sheet.open("Report", "The text", paths) })
        val chooser = shadowOf(app).nextStartedActivity
        assertEquals(Intent.ACTION_CHOOSER, chooser.action)
        return chooser.getParcelableExtra(Intent.EXTRA_INTENT)!!
    }

    @Test
    fun `a report without pictures is only text`() {
        val sent = share()
        assertEquals(Intent.ACTION_SEND, sent.action)
        assertEquals("text/plain", sent.type)
        assertEquals("The text", sent.getStringExtra(Intent.EXTRA_TEXT))
        assertEquals("Report", sent.getStringExtra(Intent.EXTRA_SUBJECT))
        assertNull(sent.getParcelableArrayListExtra<Uri>(Intent.EXTRA_STREAM))
    }

    @Test
    fun `the file with own data goes out as it is`() {
        val file = Path(File(app.cacheDir, "own-data/my-data.json").path)
        assertTrue(runBlocking { sheet.open("Data", "Data", listOf(file), "application/json") })
        val sent = shadowOf(app).nextStartedActivity.getParcelableExtra<Intent>(Intent.EXTRA_INTENT)!!
        assertEquals("application/json", sent.type)
        assertEquals(
            listOf("content://${app.packageName}.files/own-data/my-data.json"),
            sent.getParcelableArrayListExtra<Uri>(Intent.EXTRA_STREAM)!!.map { it.toString() },
        )
    }

    @Test
    fun `the chosen app may read exactly the sent pictures`() {
        val sent = share("a.webp", "b.webp")
        val places = sent.getParcelableArrayListExtra<Uri>(Intent.EXTRA_STREAM)!!.map { it.toString() }
        assertEquals(Intent.ACTION_SEND_MULTIPLE, sent.action)
        assertEquals(listOf("a", "b").map { "content://${app.packageName}.files/accidents/$it.webp" }, places)
        assertEquals(
            places,
            (0 until sent.clipData!!.itemCount).map {
                sent.clipData!!
                    .getItemAt(it)
                    .uri
                    .toString()
            },
        )
        assertTrue(sent.flags and Intent.FLAG_GRANT_READ_URI_PERMISSION != 0)
    }
}
