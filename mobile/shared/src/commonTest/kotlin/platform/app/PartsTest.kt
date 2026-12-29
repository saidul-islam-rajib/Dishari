package platform.app

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertHeightIsAtLeast
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsNotSelected
import androidx.compose.ui.test.assertIsOff
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isHeading
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performImeAction
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.v2.runComposeUiTest
import androidx.compose.ui.unit.dp
import platform.app.files.BuiltInFiles
import platform.app.looks.AppTheme
import platform.app.looks.Design
import platform.app.looks.Look
import platform.app.looks.Symbol
import platform.app.looks.SymbolList
import platform.app.looks.TextSize
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Avatar
import platform.app.looks.parts.Badge
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Chips
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Figure
import platform.app.looks.parts.Figures
import platform.app.looks.parts.Group
import platform.app.looks.parts.Headline
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Question
import platform.app.looks.parts.RoundButton
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Sheet
import platform.app.looks.parts.SwitchRow
import platform.app.looks.parts.Tiles
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.looks.parts.Wrong
import platform.app.looks.parts.back
import platform.app.looks.parts.ink
import platform.app.looks.parts.shorten
import platform.app.looks.readDesign
import platform.app.looks.readSymbols
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

private const val READABLE = 4.5f
private const val LONG_WORD = "Roadconstructionequipmentcrossing"

@OptIn(ExperimentalTestApi::class)
class PartsTest : ScreenTest() {
    private fun ComposeUiTest.show(
        look: Look = Look.Light,
        textSize: TextSize = TextSize.Normal,
        content: @Composable () -> Unit,
    ) = setContent {
        val read by produceState<Pair<Design, SymbolList>?>(null) {
            value = BuiltInFiles.readDesign() to BuiltInFiles.readSymbols()
        }
        read?.let { (design, symbols) -> AppTheme(design, look, textSize, symbols, "en", content) }
    }

    @Test
    fun every_kind_of_button_can_be_pressed_only_while_it_is_enabled() =
        runComposeUiTest {
            var pressed = 0
            show {
                Column(Modifier.verticalScroll(rememberScrollState())) {
                    ButtonKind.entries.forEach { kind ->
                        ActionButton("On $kind", { pressed++ }, kind = kind, icon = "check")
                        ActionButton("Off $kind", { pressed++ }, kind = kind, enabled = false)
                    }
                }
            }

            ButtonKind.entries.forEach { kind ->
                onNodeWithText("On $kind").performScrollTo().assertHeightIsAtLeast(48.dp).performClick()
                onNodeWithText("Off $kind").performScrollTo().assertIsNotEnabled().performClick()
            }
            assertEquals(ButtonKind.entries.size, pressed)
        }

    @Test
    fun a_button_with_only_an_icon_says_its_name() =
        runComposeUiTest {
            var pressed = 0
            show { RoundButton("arrow-left", "Back", { pressed++ }) }

            onNodeWithContentDescription("Back").assertIsEnabled().assertHeightIsAtLeast(48.dp).performClick()
            assertEquals(1, pressed)
        }

    @Test
    fun one_chip_and_one_tile_are_chosen_at_a_time() =
        runComposeUiTest {
            show {
                var chip by remember { mutableStateOf("SMS") }
                var tile by remember { mutableStateOf("Light") }
                Column {
                    Chips(listOf("WhatsApp", "SMS"), chip, { it }) { chip = it }
                    Tiles(listOf("Light", "Dark"), tile, { it }, { Symbol("sun") }) { tile = it }
                }
            }

            onNodeWithText("SMS").assertIsSelected()
            onNodeWithText("WhatsApp").performClick().assertIsSelected()
            onNodeWithText("SMS").assertIsNotSelected()
            onNodeWithText("Dark").performClick().assertIsSelected()
            onNodeWithText("Light").assertIsNotSelected()
        }

    @Test
    fun tiles_stand_three_in_a_row_and_two_with_large_text() {
        fun countRows(textSize: TextSize): Int {
            var rows = 0
            runComposeUiTest {
                val names = listOf("One", "Two", "Three", "Four", "Five", "Six")
                show(textSize = textSize) {
                    Tiles(names, "One", { it }, { Symbol("sun") }, Modifier.width(300.dp)) {}
                }
                rows = names.map { onNodeWithText(it).getUnclippedBoundsInRoot().top }.distinct().size
            }
            return rows
        }

        assertEquals(2, countRows(TextSize.Normal))
        assertEquals(3, countRows(TextSize.Largest))
    }

    @Test
    fun a_row_is_pressed_as_a_whole_and_a_switch_changes() =
        runComposeUiTest {
            var opened = 0
            show {
                var isOn by remember { mutableStateOf(false) }
                Column {
                    RowList(listOf("Family", "Contacts")) { name ->
                        ListRow(name, help = "Help of $name", lead = { IconBox("users") }, onClick = { opened++ })
                    }
                    ListRow("Only text")
                    ListRow("With a badge", end = { Badge("62%", tone = Tone.Info, icon = "clock") })
                    SwitchRow("Voice", isOn, help = "Heard over music") { isOn = it }
                    SwitchRow("Fixed", true, canChange = false) { isOn = false }
                }
            }

            onNodeWithText("Contacts").assertHeightIsAtLeast(48.dp).performClick()
            assertEquals(1, opened)
            onNode(hasText("Only text") and hasClickAction()).assertDoesNotExist()
            onNodeWithText("62%", useUnmergedTree = true).assertIsDisplayed()
            onNodeWithText("Voice").assertIsOff().performClick().assertIsOn()
            onNodeWithText("Fixed").assertIsNotEnabled().assertIsOn()
        }

    @Test
    fun the_foot_of_a_page_stays_at_the_bottom_and_scrolls_when_there_is_no_room() {
        fun measure(count: Int) =
            runComposeUiTest {
                var isBack = false
                show {
                    Page(
                        Modifier.width(300.dp).height(400.dp),
                        title = "Your account",
                        help = "Some help",
                        back = Action("Back") { isBack = true },
                        foot = { ActionButton("Save", {}) },
                    ) { repeat(count) { Words("Line $it") } }
                }

                val foot = onNodeWithText("Save")
                if (count < 5) {
                    assertTrue(foot.getUnclippedBoundsInRoot().bottom > 340.dp)
                    assertTrue(foot.getUnclippedBoundsInRoot().bottom < 400.dp)
                } else {
                    assertTrue(foot.getUnclippedBoundsInRoot().top > 400.dp)
                    foot.performScrollTo().assertIsDisplayed()
                }
                onNodeWithContentDescription("Back").performScrollTo().performClick()
                assertTrue(isBack)
                onNode(isHeading() and hasText("Your account")).assertExists()
            }

        measure(1)
        measure(60)
    }

    @Test
    fun a_page_without_a_title_shows_only_its_content() =
        runComposeUiTest {
            show { Page(tone = Tone.Deep) { Headline("Watch the road.") } }

            onNodeWithText("Watch the road.").assertIsDisplayed()
            onNodeWithContentDescription("Back").assertDoesNotExist()
        }

    @Test
    fun a_question_gives_the_answer_that_was_pressed() =
        runComposeUiTest {
            val answers = mutableListOf<String>()
            show {
                Column {
                    Question(
                        "Record video?",
                        Action("Yes") { answers += "yes" },
                        Action("No") { answers += "no" },
                    ) { Words("The rules") }
                }
            }

            onNodeWithText("The rules").assertIsDisplayed()
            onNodeWithText("Yes").performClick()
            onNodeWithText("No").performClick()
            assertEquals(listOf("yes", "no"), answers)
        }

    @Test
    fun a_question_can_have_one_answer() =
        runComposeUiTest {
            var isClosed = false
            show { Question("The rules", Action("Close") { isClosed = true }) { Words("Drive with care") } }

            onNodeWithText("Close").performClick()
            assertTrue(isClosed)
        }

    @Test
    fun an_entry_takes_text_and_the_done_key_goes_on() =
        runComposeUiTest {
            var isDone = false
            show {
                var name by remember { mutableStateOf("") }
                Column {
                    Entry("Name", name, help = "As on your papers", onDone = { isDone = true }) { name = it }
                    Entry("Note", "", isLong = true, enabled = false) {}
                }
            }

            onNodeWithText("Name").performTextInput("Salma")
            onNodeWithText("Salma").performImeAction()
            assertTrue(isDone)
            onNodeWithText("As on your papers", useUnmergedTree = true).assertIsDisplayed()
            onNodeWithText("Note").assertIsNotEnabled()
        }

    @Test
    fun everything_can_be_reached_with_the_largest_text_and_long_words() =
        runComposeUiTest {
            show(Look.Dark, TextSize.Largest) {
                Sheet(Modifier.width(320.dp).height(480.dp)) {
                    Group(LONG_WORD, help = "Help") {
                        Notice(LONG_WORD, tone = Tone.Warn, icon = "triangle-alert") { ActionButton(LONG_WORD, {}) }
                        Figures(listOf(Figure("14.2", "km"), Figure("41", "minutes"), Figure("3", "warnings")))
                        Avatar("Salma Akter")
                    }
                    Wrong("The last line")
                }
            }

            onNodeWithText("The last line").performScrollTo().assertIsDisplayed()
            onNodeWithText("warnings").performScrollTo().assertIsDisplayed()
        }

    @Test
    fun every_tone_can_be_read_in_both_looks() {
        listOf(Look.Light, Look.Dark).forEach { look ->
            runComposeUiTest {
                var pairs = emptyList<Triple<Tone, Color, Color>>()
                show(look) { pairs = Tone.entries.map { Triple(it, it.back, it.ink) } }
                waitForIdle()

                assertEquals(Tone.entries.size, pairs.size)
                pairs.forEach { (tone, back, ink) ->
                    val (dark, light) = listOf(back.luminance(), ink.luminance()).sorted()
                    val measured = (light + 0.05f) / (dark + 0.05f)
                    assertTrue(measured >= READABLE, "$tone in $look has only $measured")
                }
            }
        }
    }

    @Test
    fun a_name_is_shortened_to_at_most_two_letters() {
        assertEquals("SA", shorten("Salma Akter"))
        assertEquals("SI", shorten("  saidul   islam rajib "))
        assertEquals("R", shorten("Rafi"))
        assertEquals("", shorten(" "))
    }
}
