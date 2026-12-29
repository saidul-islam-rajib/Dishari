package platform.app

import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import androidx.compose.ui.unit.height
import kotlinx.coroutines.test.runTest
import platform.app.files.AppFiles
import platform.app.files.BuiltInFiles
import platform.app.looks.AppTheme
import platform.app.looks.Colors
import platform.app.looks.Look
import platform.app.looks.TextSize
import platform.app.looks.Theme
import platform.app.looks.readTheme
import platform.app.looks.toColor
import platform.app.settings.MemoryPreferences
import platform.app.settings.Preferences
import platform.app.texts.chooseLanguage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

private const val READABLE = 4.5f

@OptIn(ExperimentalTestApi::class)
class LooksTest : ScreenTest() {
    private val twoLanguages =
        AppFiles { path ->
            when (path) {
                "languages.json" -> """["bn", "en"]"""
                "languages/bn.json" -> """{ "app.settings": "সেটিংস", "language.name": "বাংলা" }"""
                else -> BuiltInFiles.read(path)
            }
        }

    private fun contrast(
        first: Color,
        second: Color,
    ): Float {
        val (dark, light) = listOf(first.luminance(), second.luminance()).sorted()
        return (light + 0.05f) / (dark + 0.05f)
    }

    @Test
    fun every_text_colour_is_readable_on_its_background() =
        runTest {
            val theme = BuiltInFiles.readTheme()

            listOf(theme.light, theme.dark).forEach { colors ->
                listOf(
                    colors.ink to colors.page,
                    colors.ink to colors.card,
                    colors.ink to colors.good,
                    colors.soft to colors.page,
                    colors.soft to colors.card,
                    colors.onMain to colors.main,
                    colors.main to colors.page,
                    colors.bad to colors.page,
                    colors.bad to colors.badBack,
                ).forEach { (text, back) ->
                    val measured = contrast(toColor(text), toColor(back))
                    assertTrue(measured >= READABLE, "$text on $back has only $measured")
                }
            }
        }

    @Test
    fun a_second_language_changes_the_texts_and_missing_ones_stay_english() =
        runComposeUiTest {
            setContent { App(fakeDevice(files = twoLanguages)) }
            onNode(hasText("Settings") and hasClickAction()).performClick()

            onNodeWithText("বাংলা").performScrollTo()
            onNodeWithText("বাংলা").performClick()

            onNode(hasText("সেটিংস") and hasClickAction()).assertIsDisplayed()
            onNode(hasText("Account") and hasClickAction()).assertIsDisplayed()
        }

    @Test
    fun the_language_is_the_first_known_one() {
        assertEquals("bn", chooseLanguage(listOf(null, "fr", "bn", "en"), listOf("bn", "en")))
        assertEquals("en", chooseLanguage(listOf("fr", null), listOf("bn", "en")))
        assertEquals("en", chooseLanguage(emptyList(), emptyList()))
    }

    @Test
    fun one_language_needs_no_choice() =
        runComposeUiTest {
            setContent { App(fakeDevice()) }
            onNode(hasText("Settings") and hasClickAction()).performClick()
            onNodeWithText("Language").assertDoesNotExist()
        }

    @Test
    fun the_largest_text_grows_and_everything_can_still_be_reached() =
        runComposeUiTest {
            val device = fakeDevice()
            val store = device.preferences
            setContent { App(device) }
            onNode(hasText("Settings") and hasClickAction()).performClick()
            val normal = onNodeWithText("Text size").getUnclippedBoundsInRoot().height

            onNodeWithText("Largest").performScrollTo().performClick()

            waitForIdle()
            assertEquals(TextSize.Largest, store.current.value.textSize)
            assertTrue(onNodeWithText("Text size").getUnclippedBoundsInRoot().height > normal * 1.2f)
            onNodeWithText("Largest").performScrollTo().assertIsDisplayed().assertIsSelected()
            onNodeWithText("Dark").performScrollTo().assertIsDisplayed()
        }

    @Test
    fun a_renamed_app_shows_its_new_name() =
        runComposeUiTest {
            val renamed =
                AppFiles { path ->
                    when (path) {
                        "branding.json" -> """{ "name": "Other", "owner": "Owner", "appId": "id" }"""
                        "languages/en.json" -> """{ "app.map": "Map of {name}" }"""
                        else -> BuiltInFiles.read(path)
                    }
                }
            setContent { App(fakeDevice(files = renamed)) }

            onNode(hasText("Map of Other") and hasClickAction()).assertIsDisplayed()
        }

    @Test
    fun dark_and_light_are_used_as_chosen() =
        runComposeUiTest {
            val store = MemoryPreferences()
            var page: Color? = null
            val theme = twoThemes()
            setContent {
                val preferences by store.current.collectAsState()
                AppTheme(theme, preferences.look, preferences.textSize) { page = MaterialTheme.colorScheme.background }
            }

            listOf(
                Look.Dark to theme.dark,
                Look.Light to theme.light,
                Look.System to theme.light,
            ).forEach { (look, colors) ->
                store.change(Preferences(look = look))
                waitForIdle()
                assertEquals(toColor(colors.page), page)
            }
        }

    private fun twoThemes(): Theme {
        val light =
            Colors(
                "#FFFFFF",
                "#FFFFFF",
                "#000000",
                "#000000",
                "#000000",
                "#000000",
                "#FFFFFF",
                "#FFFFFF",
                "#000000",
                "#FFFFFF",
            )
        return Theme(light, light.copy(page = "#000000"))
    }
}
