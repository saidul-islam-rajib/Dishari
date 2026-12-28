package platform.app

import kotlinx.coroutines.test.runTest
import platform.app.files.AppFiles
import platform.app.texts.Texts
import platform.app.texts.readTexts
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith

class TextsTest {
    private val files =
        AppFiles { path ->
            mapOf(
                "branding.json" to """{ "name": "Sample", "owner": "Owner", "appId": "id", "later": 1 }""",
                "languages/en.json" to """{ "a": "Hello {who} from {name}", "b": "Only English" }""",
                "languages/bn.json" to """{ "a": "{name} থেকে {who}" }""",
            ).getValue(path)
        }

    @Test
    fun values_and_the_app_name_are_filled_in() =
        runTest {
            assertEquals("Hello Amina from Sample", files.readTexts().write("a", mapOf("who" to "Amina")))
        }

    @Test
    fun a_text_missing_in_one_language_is_shown_in_english() =
        runTest {
            val texts = files.readTexts("bn")
            assertEquals("Sample থেকে Amina", texts.write("a", mapOf("who" to "Amina")))
            assertEquals("Only English", texts.write("b"))
        }

    @Test
    fun an_unknown_key_or_value_stays_visible() {
        val texts = Texts(emptyMap(), mapOf("a" to "Hello {who}"))
        assertEquals("nothing.here", texts.write("nothing.here"))
        assertEquals("Hello {who}", texts.write("a"))
        assertEquals("Hello \$1", texts.write("a", mapOf("who" to "\$1")))
    }

    @Test
    fun an_unknown_language_is_an_error() =
        runTest { assertFailsWith<NoSuchElementException> { files.readTexts("xx") } }
}
