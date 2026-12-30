package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.runBlocking
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.LOCATION
import platform.app.holemap.Place
import platform.app.location.Access
import platform.app.maps.MapPlace
import platform.app.reporting.Camera
import platform.app.reporting.DangerReport
import platform.app.reporting.NoCamera
import platform.app.reporting.ShotFolder
import platform.app.reporting.ShotKind
import platform.app.reporting.ShotResult
import platform.app.riding.Fix
import platform.app.riding.LocationSource
import platform.app.riding.Seat
import platform.app.riding.Vehicle
import platform.app.storage.MemoryStorage
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds
import kotlin.uuid.Uuid

@OptIn(ExperimentalTestApi::class)
class ReportPageTest : ScreenTest() {
    private val start = Place(23.79, 90.41)
    private val fixes = MutableSharedFlow<Fix>(replay = 1)
    private val source =
        object : LocationSource {
            override fun fixes(every: Duration): Flow<Fix> = fixes
        }
    private val map = HandMap()
    private val folder = Path(SystemTemporaryDirectory, Uuid.random().toString())
    private var elapsed = 100.seconds
    private val storage = MemoryStorage()
    private lateinit var device: Device

    @AfterTest
    fun clean() {
        if (!SystemFileSystem.exists(folder)) return
        SystemFileSystem.list(folder).forEach(SystemFileSystem::delete)
        SystemFileSystem.delete(folder)
    }

    private fun ComposeUiTest.open(
        access: Access = Access.Exact,
        camera: Camera = NoCamera,
        answer: Answer = { json("{}") },
    ) {
        device =
            fakeDevice(
                location = FakeLocation(access),
                maps = mapOf("google" to map),
                locations = source,
                elapsed = { elapsed },
                camera = camera,
                shots = ShotFolder(folder),
                mapStorage = storage,
                answer = answer,
            )
        device.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), access == Access.Exact, "en")
        setContent { App(device) }
        waitForIdle()
        onNodeWithText("Report a danger").performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text, substring = true) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.pass(time: Duration) {
        elapsed += time
        mainClock.advanceTimeBy(1000)
        waitForIdle()
    }

    private fun ComposeUiTest.stand(
        kmh: Double = 0.0,
        direction: Double? = null,
    ) {
        fixes.tryEmit(Fix(start, 6.0, elapsed, kmh / 3.6, direction = direction))
        pass(3.seconds)
    }

    private fun reports(): List<DangerReport> =
        runBlocking {
            device
                .open()
                .reports.waiting.value.all
        }

    @Test
    fun two_taps_report_a_pothole_at_the_place_of_the_phone() =
        runComposeUiTest {
            open()
            onNodeWithText("Finding your place.").assertExists()
            stand()
            press("Send the report")

            val sent = reports().single()
            assertEquals(DangerReport(sent.id, "pothole", start, 6.0, phoneMetres = 0.0, seenAt = sent.seenAt), sent)
            onNodeWithText("Sign up on the Account page", substring = true).assertExists()
        }

    @Test
    fun a_moving_phone_shows_only_that_the_rider_must_stop() =
        runComposeUiTest {
            open()
            stand(kmh = 20.0, direction = 90.0)
            onNodeWithText("Stop at a safe place first.", substring = true).assertExists()
            onNodeWithText("Send the report").assertDoesNotExist()

            stand()
            press("Send the report")
            assertEquals(90, reports().single().direction)
        }

    @Test
    fun a_passenger_reports_while_the_bus_moves_at_the_first_place_that_was_found() =
        runComposeUiTest {
            open()
            device.preferences.change(
                device.preferences.current.value
                    .copy(vehicle = Vehicle.Bus, seat = Seat.Passenger),
            )
            waitForIdle()
            stand(kmh = 40.0, direction = 90.0)
            onNodeWithText("Stop at a safe place first.", substring = true).assertDoesNotExist()
            press("Send the report")

            val sent = reports().single()
            assertEquals(start, sent.place)
            assertEquals(90, sent.direction)
        }

    @Test
    fun without_gps_the_place_must_be_chosen_by_hand() =
        runComposeUiTest {
            open(access = Access.Refused)
            onNodeWithText("Your place isn't known.", substring = true).assertExists()
            onNodeWithText("Send the report").assertIsNotEnabled()

            val middle = map.shown!!.place
            map.move(middle)
            waitForIdle()
            onNodeWithText("Send the report").assertIsNotEnabled()
            map.move(middle.copy(latitude = 23.8))
            waitForIdle()
            onNodeWithText("Send the report").assertIsEnabled()
            press("Send the report")

            val sent = reports().single()
            assertEquals(23.8, sent.place.latitude)
            assertNull(sent.accuracyMetres)
            assertNull(sent.phoneMetres)
        }

    @Test
    fun a_pretended_place_is_told() =
        runComposeUiTest {
            open()
            fixes.tryEmit(Fix(start, 6.0, elapsed, 0.0, isPretended = true))
            pass(3.seconds)
            press("Send the report")
            assertTrue(reports().single().pretended)
        }

    @Test
    fun gps_that_never_answers_ends_in_the_choice_by_hand() =
        runComposeUiTest {
            open()
            onNodeWithText("Finding your place.").assertExists()
            pass(9.seconds)
            onNodeWithText("Your place isn't known.", substring = true).assertExists()
        }

    @Test
    fun a_moved_map_and_another_type_and_a_note_are_kept() =
        runComposeUiTest {
            open()
            stand()
            map.move(MapPlace(23.7905, 90.41, 18.0))
            waitForIdle()
            press("Show all")
            press("Loose sand")
            onNodeWithText("Note, if you want").performScrollTo().performTextInput(" After the bridge ")
            press("Send the report")

            val sent = reports().single()
            assertEquals(listOf("loose_sand", "After the bridge"), listOf(sent.type, sent.note))
            assertEquals(Place(23.7905, 90.41), sent.place)
            assertNull(sent.accuracyMetres)
            assertEquals(56.0, sent.phoneMetres!!, 1.0)
        }

    @Test
    fun pictures_and_a_short_video_go_with_the_report_up_to_the_limit() =
        runComposeUiTest {
            val camera = FakeCamera()
            open(camera = camera)
            stand()
            repeat(3) { press("Add a picture") }
            press("Add a short video")
            onNodeWithText("Add a picture").assertDoesNotExist()
            press("Remove file 1")
            press("Send the report")

            val files = reports().single().files
            assertEquals(listOf("jpg", "jpg", "mp4"), files.map { it.substringAfterLast('.') })
            assertEquals(files.toSet(), SystemFileSystem.list(folder).map { it.name }.toSet())
            assertEquals(ShotKind.Video to 10.seconds, camera.asked.last())
        }

    @Test
    fun a_refused_or_broken_camera_never_stops_the_report() =
        runComposeUiTest {
            open(camera = FakeCamera(ShotResult.NotAllowed, ShotResult.NotPossible, ShotResult.Cancelled))
            stand()
            press("Add a picture")
            onNodeWithText("The phone doesn't let the app use the camera.", substring = true).assertExists()
            press("Open the phone's settings")
            assertEquals(1, (device.location as FakeLocation).opened)
            press("Add a picture")
            onNodeWithText("The camera didn't work.", substring = true).assertExists()
            press("Add a picture")
            onNodeWithText("The camera didn't work.", substring = true).assertDoesNotExist()
            press("Send the report")
            assertTrue(reports().single().files.isEmpty())
        }

    @Test
    fun an_empty_picture_counts_as_a_broken_camera() =
        runComposeUiTest {
            open(camera = FakeCamera(content = ""))
            stand()
            press("Add a picture")
            onNodeWithText("The camera didn't work.", substring = true).assertExists()
            assertTrue(SystemFileSystem.list(folder).isEmpty())
        }

    @Test
    fun cancelling_sends_nothing_and_leaves_no_files() =
        runComposeUiTest {
            open(camera = FakeCamera())
            stand()
            press("Add a picture")
            onNodeWithContentDescription("Cancel").performScrollTo().performClick()
            waitForIdle()
            onNodeWithText("Report a danger").assertExists()
            assertTrue(reports().isEmpty())
            assertFalse(SystemFileSystem.list(folder).isNotEmpty())
        }
}
