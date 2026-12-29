package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.runTest
import kotlinx.io.buffered
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.files.SystemTemporaryDirectory
import kotlinx.io.writeString
import platform.app.account.Session
import platform.app.connection.Network
import platform.app.connection.NetworkWatch
import platform.app.holemap.Place
import platform.app.reporting.DangerReport
import platform.app.reporting.SendRun
import platform.app.reporting.ShotFolder
import platform.app.reporting.ShotKind
import platform.app.storage.MemoryStorage
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.uuid.Uuid

@OptIn(ExperimentalTestApi::class)
class ReportStateTest : ScreenTest() {
    private val evidence = FakeEvidence()
    private val folder = Path(SystemTemporaryDirectory, Uuid.random().toString())
    private val shots = ShotFolder(folder)
    private val network = MutableStateFlow(Network.Paid)

    private val device by lazy {
        val safe = MemoryStorage()
        runBlocking { Session(safe, fakeServer(answer = evidence.answer)).signIn(emptyMap()) }
        fakeDevice(
            safeStorage = safe,
            shots = shots,
            network =
                object : NetworkWatch {
                    override val state = network
                },
            answer = evidence.answer,
        )
    }

    @AfterTest
    fun clean() {
        shots.keepOnly(emptySet())
        SystemFileSystem.delete(folder, mustExist = false)
    }

    private fun addReport() {
        val name = shots.reserve(ShotKind.Picture)
        SystemFileSystem.sink(shots.find(name)).buffered().use { it.writeString("picture") }
        val report =
            DangerReport(
                Uuid.random().toString(),
                "pothole",
                Place(23.8, 90.4),
                seenAt = Clock.System.now(),
                files = listOf(name),
            )
        runBlocking { device.open().reports.add(report) }
    }

    private fun ComposeUiTest.open() {
        addReport()
        setContent { App(device) }
        waitForIdle()
    }

    @Test
    fun the_rider_can_send_the_waiting_pictures_with_mobile_data() =
        runComposeUiTest {
            open()
            onNodeWithText("Pictures or videos waiting for Wi-Fi: 1.").assertExists()
            onNodeWithText("Send pictures and videos with mobile data too").performScrollTo().performClick()
            waitForIdle()
            assertEquals(1, evidence.finished.size)
            onNodeWithText("Wi-Fi", substring = true).assertDoesNotExist()
        }

    @Test
    fun a_missing_birth_date_leads_to_the_account_page() =
        runComposeUiTest {
            evidence.age = """{ "stated": false }"""
            network.value = Network.Free
            open()
            onNodeWithText("Enter your birth date before you send pictures or videos.").assertExists()
            onNodeWithText("Open the Account page").performScrollTo().performClick()
            waitForIdle()
            onNode(hasText("Account") and hasClickAction()).assertIsSelected()
        }

    private fun run(use: suspend TestScope.(SendRun, MutableList<Boolean>) -> Unit) =
        runTest(StandardTestDispatcher()) {
            use(SendRun(backgroundScope) { device.open() }, mutableListOf())
        }

    @Test
    fun a_run_with_the_app_closed_sends_all_and_ends() =
        run { sending, ends ->
            network.value = Network.Free
            addReport()
            sending.start { ends += it }
            testScheduler.runCurrent()
            assertEquals(listOf(true), ends)
            assertEquals(1, evidence.finished.size)
        }

    @Test
    fun a_run_that_can_send_nothing_ends_and_asks_for_another() =
        run { sending, ends ->
            addReport()
            evidence.isOnline = false
            sending.start { ends += it }
            testScheduler.runCurrent()
            assertEquals(listOf(false), ends)

            evidence.isOnline = true
            network.value = Network.Free
            sending.start { ends += it }
            testScheduler.runCurrent()
            assertEquals(listOf(false, true), ends)
        }

    @Test
    fun a_stopped_run_says_nothing() =
        run { sending, ends ->
            addReport()
            sending.start { ends += it }
            sending.stop()
            testScheduler.runCurrent()
            assertTrue(ends.isEmpty())
        }
}
