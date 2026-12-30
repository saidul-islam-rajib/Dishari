package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.runBlocking
import kotlinx.datetime.DateTimeUnit
import kotlinx.datetime.plus
import kotlinx.io.files.Path
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.accident.toDay
import platform.app.account.Session
import platform.app.holemap.Place
import platform.app.joining.WorkPhoto
import platform.app.joining.WorkPhotoState
import platform.app.reporting.ShotFolder
import platform.app.reporting.ShotResult
import platform.app.riding.Fix
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration.Companion.seconds
import kotlin.uuid.Uuid

private const val PLACE = "identity/rider/work-photo"
private const val AGREE = "The team may compare this photo with my papers"

@OptIn(ExperimentalTestApi::class)
class WorkPhotoTest : ScreenTest() {
    private val server = FakeIdentity().apply { rider = riderWith("Approved", listOf(BIKE), hasPassedLesson = true) }
    private val safe = MemoryStorage()
    private val folder = ShotFolder(Path(SystemTemporaryDirectory, "work-${Uuid.random()}"))
    private var camera = FakeCamera()
    private val today = Clock.System.now().toDay()
    private val tomorrow = today.plus(1, DateTimeUnit.DAY)
    private val yesterday = today.plus(-1, DateTimeUnit.DAY)
    private lateinit var device: Device

    private fun ComposeUiTest.open() {
        val session = Session(safe, fakeServer(answer = server.answer))
        runBlocking {
            session.signIn(emptyMap())
            session.readAccount()
        }
        device = fakeDevice(MemoryStorage(), safe, camera = camera, papers = folder, answer = server.answer)
        setContent { App(device) }
        waitForIdle()
        onNode(hasText("Account") and hasClickAction()).performClick()
        waitForIdle()
        press("Rider account")
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.see(
        text: String,
        isPart: Boolean = false,
    ) = onNodeWithText(text, substring = isPart).assertExists()

    private fun ComposeUiTest.send() = onNodeWithText("Send the photo").performScrollTo()

    @Test
    fun an_asked_photo_is_sent_after_the_rider_agreed() =
        runComposeUiTest {
            server.work = workPhoto("None", tomorrow, today)
            open()
            see("Send it now. You can work until", isPart = true)
            press("Photo before work")
            see("Take a photo of your face with your helmet on. Open the visor and stand in good light.")
            press("Take the picture")
            send().assertIsNotEnabled()
            press(AGREE)
            send().assertIsEnabled()
            server.afterSend = { server.work = workPhoto("Waiting", tomorrow, today, hasAgreed = true) }
            press("Send the photo")

            see("Thank you, your photo is sent")
            assertEquals(1, server.find("identity/pictures").size)
            val body = server.find(PLACE).single()
            assertTrue("\"agrees\":true" in body && "\"note\":null" in body, body)
            assertEquals(listOf(2000), camera.shrunk)
        }

    @Test
    fun a_refused_photo_says_why_and_takes_an_answer() =
        runComposeUiTest {
            server.work =
                workPhoto("Refused", yesterday, today, hasAgreed = true, extra = """, "refusal": "no_helmet"""")
            open()
            see("No new trips until the team accepts your photo. Send it now.")
            press("Photo before work")
            see("No helmet in sight.", isPart = true)
            onNodeWithText(AGREE).assertDoesNotExist()
            press("Take the picture")
            onNode(hasText("Words for the team (optional)") and hasSetTextAction())
                .performScrollTo()
                .performTextReplacement(" It is black ")
            press("Send the photo")

            assertTrue("\"note\":\"It is black\"" in server.find(PLACE).single())
        }

    @Test
    fun nothing_is_asked_while_the_rider_moves() =
        runComposeUiTest {
            server.work = workPhoto("None", tomorrow, today)
            open()
            press("Photo before work")
            drive(15.0)
            see("You are moving. Stop at a safe place first, then take the photo.")
            onNodeWithText("Take the picture").assertDoesNotExist()
            drive(0.0)
            see("Take the picture")
        }

    @Test
    fun a_photo_that_is_not_due_only_says_when() =
        runComposeUiTest {
            server.work = workPhoto("Accepted", tomorrow, tomorrow, hasAgreed = true)
            open()
            see("All good. The next photo is asked from", isPart = true)
            press("Photo before work")
            onNodeWithText("Take the picture").assertDoesNotExist()
        }

    @Test
    fun a_waiting_photo_after_the_last_day_says_that_work_waits() =
        runComposeUiTest {
            server.work = workPhoto("Waiting", yesterday, yesterday, hasAgreed = true)
            open()
            see("The team is looking at your photo. New trips start after the answer.")
        }

    @Test
    fun a_rider_who_is_not_asked_sees_nothing_about_photos() =
        runComposeUiTest {
            open()
            see("You're a rider now")
            onNodeWithText("Photo before work").assertDoesNotExist()
        }

    @Test
    fun a_photo_lost_on_the_way_is_sent_again() =
        runComposeUiTest {
            server.work = workPhoto("None", tomorrow, today, hasAgreed = true)
            server.refuse(PLACE, "papers.unknown_picture")
            open()
            press("Photo before work")
            press("Take the picture")
            press("Send the photo")
            see("This picture is not known. Take it again.")
            press("Send the photo")

            assertEquals(2, server.find("identity/pictures").size)
            assertEquals(2, server.find(PLACE).size)
        }

    @Test
    fun a_camera_that_is_not_allowed_says_how_to_go_on() =
        runComposeUiTest {
            camera = FakeCamera(ShotResult.NotAllowed)
            server.work = workPhoto("None", tomorrow, today, hasAgreed = true)
            open()
            press("Photo before work")
            press("Take the picture")
            see("The phone doesn't let the app use the camera. Allow it to take pictures of your papers.")
            send().assertIsNotEnabled()
        }

    @Test
    fun the_days_of_a_photo_count_whole_days() {
        val photo = WorkPhoto(goodUntil = today, sendFrom = today)

        assertFalse(photo.isClosed(today))
        assertTrue(photo.isClosed(tomorrow))
        assertTrue(photo.isAsked(today))
        assertFalse(photo.isAsked(yesterday))
        assertFalse(photo.copy(state = WorkPhotoState.Waiting).isAsked(today))
    }

    private fun ComposeUiTest.drive(speed: Double) {
        runBlocking { device.open().safety.take(Fix(Place(23.8, 90.4), 5.0, 1.seconds, speed)) }
        waitForIdle()
    }
}
