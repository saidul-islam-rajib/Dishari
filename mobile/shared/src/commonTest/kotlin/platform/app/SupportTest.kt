package platform.app

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.platform.UriHandler
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.respond
import io.ktor.http.HttpStatusCode
import io.ktor.http.headersOf
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.connection.ServerRefusal
import platform.app.holemap.MapCopy
import platform.app.riding.RideKeeper
import platform.app.storage.MemoryStorage
import platform.app.support.PhonePart
import platform.app.support.PhoneParts
import platform.app.support.Update
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration

private const val TOO_OLD = """{ "errors": [{ "code": "request.update_app", "details": { "lowest": "9.0.0" } }] }"""
private const val STORE = "https://store.example/app"

@OptIn(ExperimentalTestApi::class)
class SupportTest : ScreenTest() {
    private fun ComposeUiTest.openSettings() {
        onNode(hasText("Settings") and hasClickAction()).performClick()
        waitForIdle()
    }

    @Test
    fun only_a_lower_version_is_older() {
        assertTrue(Update.isOlder("1.2.3", "1.2.4"))
        assertTrue(Update.isOlder("1.9.0", "1.10.0"))
        assertTrue(Update.isOlder("1.9.9", "2.0.0"))
        assertFalse(Update.isOlder("1.2.4", "1.2.4"))
        assertFalse(Update.isOlder("1.2.4-beta", "1.2.4"))
        assertFalse(Update.isOlder("2.0.0", "1.9.9"))
        listOf(null, "", "2", "2.0", "a.b.c").forEach { assertFalse(Update.isOlder("1.0.0", it)) }
        assertFalse(Update.isOlder("unknown", "1.0.0"))
    }

    @Test
    fun a_refused_version_is_remembered_until_the_app_is_updated_or_accepted_again() =
        runTest {
            val storage = MemoryStorage()
            var isOld = true
            val update = Update(storage, "1.2.3")
            val server =
                fakeServer(update = update) {
                    if (isOld) json(TOO_OLD, HttpStatusCode.UpgradeRequired) else json("{}")
                }

            assertFailsWith<ServerRefusal> { server.send("accounts", "a") }
            assertEquals("9.0.0", update.needed.value)
            assertEquals("9.0.0", Update(storage, "1.2.3").needed.value)
            assertNull(Update(storage, "9.0.0").needed.value)

            isOld = false
            server.send("accounts", "a")
            assertNull(update.needed.value)
            assertNull(storage.read("update"))
        }

    @Test
    fun an_old_app_says_so_even_offline_and_opens_the_store() =
        runComposeUiTest {
            val storage = MemoryStorage()
            storage.write("update", "9.0.0")
            storage.write("settings", """{ "values": { "apps.store_android": "$STORE" } }""")
            val opened = mutableListOf<String>()
            val links =
                object : UriHandler {
                    override fun openUri(uri: String) {
                        opened += uri
                        if (opened.size > 1) throw IllegalArgumentException("no browser")
                    }
                }
            val device = fakeDevice(storage) { throw IOException("no internet") }
            setContent { CompositionLocalProvider(LocalUriHandler provides links) { App(device) } }

            onNodeWithText("Update to 9.0.0 or newer.", substring = true).assertExists()
            onNodeWithText("No internet. The app uses what it has saved.").assertExists()
            repeat(2) { onNodeWithText("Update").performScrollTo().performClick() }
            assertEquals(listOf(STORE, STORE), opened)
        }

    @Test
    fun an_old_app_still_gets_the_hole_map_and_knows_that_it_is_old() =
        runTest {
            val update = Update(MemoryStorage(), "1.2.3")
            val server =
                fakeServer(update = update) { respond("{}", headers = headersOf("App-Lowest-Version", "9.0.0")) }
            server.send("live", "hole-map")
            assertEquals("9.0.0", update.needed.value)
        }

    @Test
    fun the_update_waits_until_the_ride_ends() =
        runComposeUiTest {
            val storage = MemoryStorage()
            storage.write("update", "9.0.0")
            RideKeeper(
                MutableStateFlow(builtInSettings()),
                MutableStateFlow(MapCopy()),
                storage,
                { Duration.ZERO },
            ).start()
            setContent { App(fakeDevice(storage) { throw IOException("no internet") }) }
            openSettings()
            onNodeWithText("Update to 9.0.0 or newer.", substring = true).assertDoesNotExist()
        }

    @Test
    fun without_a_store_page_there_is_no_button() =
        runComposeUiTest {
            setContent { App(fakeDevice { json(TOO_OLD, HttpStatusCode.UpgradeRequired) }) }
            onNodeWithText("Update to 9.0.0 or newer.", substring = true).assertExists()
            onNodeWithText("Update").assertDoesNotExist()
        }

    @Test
    fun a_missing_part_is_explained_once_and_stays_in_the_settings() =
        runComposeUiTest {
            val motion = "This phone has no motion sensors, so it can't feel bumps. Warnings still work."
            setContent { App(fakeDevice(missing = setOf(PhonePart.Motion))) }
            onNodeWithText(motion).assertExists()
            onNodeWithText("I understand").performClick()
            onNodeWithText(motion).assertDoesNotExist()
            openSettings()
            onNodeWithText(motion).assertExists()
        }

    @Test
    fun a_complete_phone_is_told_so() =
        runComposeUiTest {
            setContent { App(fakeDevice()) }
            openSettings()
            onNodeWithText("This phone has everything the app needs.").assertExists()
        }

    @Test
    fun another_missing_part_is_news_again() {
        val storage = MemoryStorage()
        PhoneParts(storage, setOf(PhonePart.Vibration)).markSeen()
        assertFalse(PhoneParts(storage, setOf(PhonePart.Vibration)).isNews.value)
        assertTrue(PhoneParts(storage, setOf(PhonePart.Vibration, PhonePart.Location)).isNews.value)
        assertFalse(PhoneParts(storage, emptySet()).isNews.value)
    }
}
