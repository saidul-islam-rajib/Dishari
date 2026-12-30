package platform.app

import kotlinx.io.files.Path
import platform.Foundation.NSURL
import platform.app.accident.listParts
import kotlin.test.Test
import kotlin.test.assertEquals

class IosShareTest {
    @Test
    fun the_text_and_the_pictures_are_shared() {
        val parts = listParts("The text", listOf(Path("/tmp/a.webp")))
        assertEquals("The text", parts[0])
        assertEquals("/tmp/a.webp", (parts[1] as NSURL).path)
    }
}
