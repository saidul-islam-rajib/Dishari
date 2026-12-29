package platform.app

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.connection.ServerRefusal
import platform.app.looks.Look
import platform.app.settings.Preferences
import platform.app.settings.RemoteSettings
import platform.app.settings.SavedPreferences
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertNull

@OptIn(ExperimentalTestApi::class, ExperimentalCoroutinesApi::class)
class SettingsTest : ScreenTest() {
    private val builtIn = mapOf("a" to "1", "b" to "2.5", "apps.refresh_seconds" to "300")

    private fun settings(
        storage: MemoryStorage = MemoryStorage(),
        answer: Answer,
    ) = RemoteSettings(fakeServer(answer = answer), storage, builtIn, 10)

    @Test
    fun the_built_in_values_work_before_the_first_answer() =
        runTest {
            val settings = settings { throw IOException("no internet") }
            assertFailsWith<ServerRefusal> { settings.refresh() }
            assertEquals(1, settings.values.value.wholeNumber("a"))
            assertEquals(2.5, settings.values.value.number("b"))
        }

    @Test
    fun received_values_are_kept_for_the_next_offline_start() =
        runTest {
            val storage = MemoryStorage()
            settings(storage) { json("""{ "a": "9" }""", tag = "\"t1\"") }.refresh()

            val later = settings(storage) { throw IOException("no internet") }

            assertEquals("9", later.values.value.text("a"))
            assertEquals(2.5, later.values.value.number("b"))
        }

    @Test
    fun unchanged_settings_are_not_sent_again() =
        runTest {
            val tags = mutableListOf<String?>()
            val settings =
                settings {
                    tags += it.headers["If-None-Match"]
                    if (tags.size ==
                        1
                    ) {
                        json("""{ "a": "9" }""", tag = "\"t1\"")
                    } else {
                        json("", HttpStatusCode.NotModified)
                    }
                }
            settings.refresh()
            settings.refresh()
            assertEquals(listOf(null, "\"t1\""), tags)
            assertEquals("9", settings.values.value.text("a"))
        }

    @Test
    fun a_damaged_file_and_a_wrong_value_fall_back_to_the_built_in_ones() =
        runTest {
            val storage = MemoryStorage()
            storage.write("settings", """{ "values": """)
            val settings = settings(storage) { json("""{ "a": "many", "b": "" }""") }
            assertEquals(1, settings.values.value.wholeNumber("a"))
            assertNull(storage.read("settings"))

            settings.refresh()

            assertEquals(1, settings.values.value.wholeNumber("a"))
            assertEquals(2.5, settings.values.value.number("b"))
        }

    @Test
    fun an_answer_from_something_else_changes_nothing() =
        runTest {
            val settings = settings { json("<html>") }
            assertFailsWith<ServerRefusal> { settings.refresh() }
            assertEquals("1", settings.values.value.text("a"))
        }

    @Test
    fun a_lost_connection_is_tried_again_sooner_than_a_normal_refresh() =
        runTest {
            var asked = 0
            val settings = settings { if (++asked == 1) throw IOException("lost") else json("{}") }
            val work = backgroundScope.launch { settings.keepFresh() }

            runCurrent()
            assertEquals(1, asked)
            advanceTimeBy(10_001)
            assertEquals(2, asked)
            advanceTimeBy(290_000)
            assertEquals(2, asked)
            advanceTimeBy(10_001)
            assertEquals(3, asked)
            work.cancel()
        }

    @Test
    fun choices_stay_after_a_restart_and_damaged_ones_start_again() {
        val storage = MemoryStorage()
        SavedPreferences(storage).change(Preferences(look = Look.Dark))
        assertEquals(Look.Dark, SavedPreferences(storage).current.value.look)

        storage.write("preferences", """{ "look": "Purple" }""")
        assertEquals(Preferences(), SavedPreferences(storage).current.value)
    }

    @Test
    fun without_internet_the_app_opens_and_says_so() =
        runComposeUiTest {
            setContent { App(fakeDevice { throw IOException("no internet") }) }
            onNodeWithText("No internet. The app uses what it has saved.").assertIsDisplayed()
            onNode(hasText("Settings") and hasClickAction()).performClick()
            onNodeWithText("Text size").assertExists()
        }

    @Test
    fun with_internet_nothing_is_said_about_it() =
        runComposeUiTest {
            setContent { App(fakeDevice()) }
            onNode(hasText("Map") and hasClickAction()).assertIsDisplayed()
            onNodeWithText("No internet. The app uses what it has saved.").assertDoesNotExist()
        }
}
