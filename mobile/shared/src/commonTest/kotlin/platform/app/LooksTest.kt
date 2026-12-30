package platform.app

import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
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
import kotlinx.serialization.SerializationException
import kotlinx.serialization.json.Json
import platform.app.files.AppFiles
import platform.app.files.BuiltInFiles
import platform.app.looks.AppTheme
import platform.app.looks.Design
import platform.app.looks.Look
import platform.app.looks.Looks
import platform.app.looks.SymbolList
import platform.app.looks.TextSize
import platform.app.looks.families
import platform.app.looks.readDesign
import platform.app.looks.readSymbols
import platform.app.settings.MemoryPreferences
import platform.app.settings.Preferences
import platform.app.texts.chooseLanguage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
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
            val design = BuiltInFiles.readDesign()

            listOf(design.colors.light, design.colors.dark).forEach { colors ->
                listOf(
                    colors.ink to colors.page,
                    colors.ink to colors.card,
                    colors.ink to colors.mainSoft,
                    colors.soft to colors.page,
                    colors.soft to colors.card,
                    colors.onMain to colors.main,
                    colors.main to colors.page,
                    colors.bad to colors.page,
                    colors.bad to colors.badSoft,
                    colors.onWarn to colors.warn,
                    colors.onDeep to colors.mainDeep,
                ).forEach { (text, back) ->
                    val measured = contrast(text, back)
                    assertTrue(measured >= READABLE, "$text on $back has only $measured")
                }
            }
        }

    @Test
    fun a_missing_name_in_the_design_is_noticed_at_once() =
        runTest {
            val broken = AppFiles { path -> BuiltInFiles.read(path).replace("\"mainDeep\"", "\"other\"") }

            assertFailsWith<SerializationException> { broken.readDesign() }
        }

    @Test
    fun every_language_gets_letters_that_the_app_brings() =
        runTest {
            val letters = BuiltInFiles.readDesign().letters

            assertEquals("Hind Siliguri", letters.nameFor("bn"))
            assertEquals(letters.usual, letters.nameFor("fr"))
            assertTrue((letters.languages.values + letters.usual).all(families::containsKey))
        }

    @Test
    fun an_unknown_danger_still_gets_an_icon_and_a_wrong_name_is_noticed() =
        runTest {
            val symbols = BuiltInFiles.readSymbols()

            assertEquals(symbols.lines(symbols.unknownDanger), symbols.danger("fallen_tree"))
            assertTrue(symbols.danger("pothole") != symbols.danger("fallen_tree"))
            assertFailsWith<IllegalStateException> { symbols.lines("no-such-icon") }
        }

    @Test
    fun every_way_to_get_a_code_has_an_icon_also_one_that_comes_later() =
        runTest {
            val symbols = BuiltInFiles.readSymbols()

            (listOf("WhatsApp", "Sms", "Email", "Call").map(symbols::way) + symbols.way("Later")).forEach {
                assertTrue(symbols.lines(it).isNotEmpty())
            }
            assertEquals(symbols.unknownWay, symbols.way("Later"))
            assertEquals(
                4,
                symbols.ways.values
                    .distinct()
                    .size,
            )
        }

    @Test
    fun every_kind_of_office_has_an_icon_also_one_that_comes_later() =
        runTest {
            val symbols = BuiltInFiles.readSymbols()

            (symbols.offices.keys.map(symbols::office) + symbols.office("Later")).forEach {
                assertTrue(symbols.lines(it).isNotEmpty())
            }
            assertEquals(symbols.unknownOffice, symbols.office("Later"))
        }

    @Test
    fun the_screen_stays_on_during_a_ride_only_when_the_person_wants_it() =
        runComposeUiTest {
            val device = fakeDevice()
            setContent { App(device) }
            onNode(hasText("Settings") and hasClickAction()).performClick()
            assertEquals(false, device.preferences.current.value.keepsScreenOn)

            onNode(hasText("Keep the screen on while riding")).performScrollTo().performClick()

            assertEquals(true, device.preferences.current.value.keepsScreenOn)
        }

    @Test
    fun a_design_is_written_the_way_it_was_read() =
        runTest {
            val design = BuiltInFiles.readDesign()

            val copy = Json.decodeFromString<Design>(Json.encodeToString(design))

            assertEquals(design, copy)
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
            var design: Design? = null
            setContent {
                val preferences by store.current.collectAsState()
                val read by produceState<Pair<Design, SymbolList>?>(null) {
                    value = BuiltInFiles.readDesign() to BuiltInFiles.readSymbols()
                }

                read?.let { (found, symbols) ->
                    design = found
                    AppTheme(found, preferences.look, preferences.textSize, symbols, "en") {
                        page = Looks.colors.page
                        assertEquals(page, MaterialTheme.colorScheme.background)
                    }
                }
            }
            waitUntil { design != null }
            val colors = design!!.colors

            listOf(
                Look.Dark to colors.dark,
                Look.Light to colors.light,
                Look.System to colors.light,
            ).forEach { (look, chosen) ->
                store.change(Preferences(look = look))
                waitForIdle()
                assertEquals(chosen.page, page)
            }
        }
}
