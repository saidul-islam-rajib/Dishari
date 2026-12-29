package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.runBlocking
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.account.Session
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.LOCATION
import platform.app.collecting.VISIT_HOLES
import platform.app.collecting.dangersWithin
import platform.app.holemap.Danger
import platform.app.holemap.Place
import platform.app.location.Access
import platform.app.reporting.Camera
import platform.app.reporting.DangerReport
import platform.app.reporting.HoleVisit
import platform.app.reporting.NoCamera
import platform.app.reporting.ShotFolder
import platform.app.reporting.ShotResult
import platform.app.reporting.VisitResult
import platform.app.reporting.Whereabouts
import platform.app.riding.Fix
import platform.app.riding.LocationSource
import platform.app.storage.MemoryStorage
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds
import kotlin.uuid.Uuid

@OptIn(ExperimentalTestApi::class)
class VisitCardTest : ScreenTest() {
    private val hole = Place(23.78, 90.405)
    private val holeId = "01a2bff8-0000-7000-8000-000000000001"
    private val fixes = MutableSharedFlow<Fix>(replay = 1)
    private val source =
        object : LocationSource {
            override fun fixes(every: Duration): Flow<Fix> = fixes
        }
    private val folder = Path(SystemTemporaryDirectory, "visits-${Uuid.random()}")
    private var elapsed = 100.seconds
    private lateinit var device: Device

    @AfterTest
    fun clean() {
        if (!SystemFileSystem.exists(folder)) return
        SystemFileSystem.list(folder).forEach(SystemFileSystem::delete)
        SystemFileSystem.delete(folder)
    }

    private fun ComposeUiTest.open(
        camera: Camera = FakeCamera(),
        right: String = VISIT_HOLES,
    ) {
        val safe = MemoryStorage()
        val evidence = FakeEvidence()
        val answer: Answer = {
            when (it.url.encodedPath.substringAfterLast('/')) {
                "permissions" -> json("""["$right"]""")
                "hole-map" -> json(phoneSamples.getValue("hole-map"))
                "cells" -> json(phoneSamples.getValue("cells"))
                "danger-types" -> json(phoneSamples.getValue("danger-types"))
                "visits" -> json("{}", HttpStatusCode.InternalServerError)
                else -> evidence.answer(this, it)
            }
        }
        runBlocking { Session(safe, fakeServer(answer = answer)).signIn(emptyMap()) }
        device =
            fakeDevice(
                safeStorage = safe,
                location = FakeLocation(Access.Exact),
                locations = source,
                elapsed = { elapsed },
                camera = camera,
                shots = ShotFolder(folder),
                answer = answer,
            )
        device.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), true, "en")
        setContent { App(device) }
        waitForIdle()
        val parts = runBlocking { device.open() }
        waitUntil(timeoutMillis = 10_000) {
            right in parts.rights.value &&
                parts.holeMap.copy.value.dangers
                    .isNotEmpty()
        }
    }

    private fun ComposeUiTest.stand(
        metresAway: Double,
        accuracy: Double = 6.0,
        kmh: Double = 0.0,
        isPretended: Boolean = false,
    ) {
        val place = hole.moved(0.0, metresAway)
        fixes.tryEmit(Fix(place, accuracy, elapsed, kmh / 3.6, isPretended = isPretended))
        elapsed += 3.seconds
        mainClock.advanceTimeBy(1000)
        waitForIdle()
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun visits(): List<DangerReport> =
        runBlocking {
            device
                .open()
                .reports.waiting.value.all
        }

    @Test
    fun standing_at_a_hole_offers_a_visit_with_a_live_photo() =
        runComposeUiTest {
            open()
            stand(metresAway = 10.0)
            onNodeWithText("You are at a danger: Pothole").assertExists()
            press("Still there, take a photo")

            val sent = visits().single()
            assertEquals(HoleVisit(holeId, VisitResult.Found), sent.visit)
            assertEquals(10.0, sent.place.metresTo(hole), 0.1)
            assertEquals(listOf(6.0, false), listOf(sent.accuracyMetres, sent.pretended))
            assertTrue(SystemFileSystem.exists(Path(folder, sent.files.single())))
            onNodeWithText("Visit saved.", substring = true).assertExists()
            onNodeWithText("Still there, take a photo").assertDoesNotExist()
        }

    @Test
    fun a_repair_and_a_pretended_place_are_told_as_they_are() =
        runComposeUiTest {
            open()
            stand(metresAway = 5.0, isPretended = true)
            press("Repaired, take a photo")
            val sent = visits().single()
            assertEquals(VisitResult.Repaired to true, sent.visit?.result to sent.pretended)
        }

    @Test
    fun far_away_moving_or_unsure_there_is_nothing_to_visit() =
        runComposeUiTest {
            open()
            stand(metresAway = 100.0)
            onNodeWithText("You are at a danger", substring = true).assertDoesNotExist()
            stand(metresAway = 5.0, kmh = 20.0)
            onNodeWithText("You are at a danger", substring = true).assertDoesNotExist()
            stand(metresAway = 5.0, accuracy = 30.0)
            onNodeWithText("A danger is near", substring = true).assertExists()
            onNodeWithText("Still there, take a photo").assertDoesNotExist()
        }

    @Test
    fun without_a_photo_there_is_no_visit() =
        runComposeUiTest {
            open(camera = FakeCamera(ShotResult.Cancelled, ShotResult.NotAllowed))
            stand(metresAway = 5.0)
            press("Still there, take a photo")
            press("Still there, take a photo")
            onNodeWithText("The phone doesn't let the app use the camera.", substring = true).assertExists()
            assertTrue(visits().isEmpty())
        }

    @Test
    fun riders_and_phones_without_a_camera_are_offered_no_visit() {
        listOf(NoCamera to VISIT_HOLES, FakeCamera() to "reports.review").forEach { (camera, right) ->
            runComposeUiTest {
                open(camera, right)
                stand(metresAway = 5.0)
                onNodeWithText("You are at a danger", substring = true).assertDoesNotExist()
            }
        }
    }

    @Test
    fun the_nearest_danger_comes_first_and_ended_ones_are_left_out() {
        val here = Whereabouts.Standing(hole, 5.0, null)

        fun danger(
            id: String,
            metres: Double,
            isOver: Boolean = false,
        ) = hole.moved(90.0, metres).let {
            Danger(id, "pothole", it.latitude, it.longitude, endsAt = Replay.noon.takeIf { isOver })
        }

        val map = mapWith(listOf(danger("far", 21.0), danger("b", 19.0), danger("a", 2.0), danger("over", 1.0, true)))
        assertEquals(listOf("a", "b"), map.dangersWithin(20.0, here, Replay.noon + 1.seconds).map { it.id })
    }
}
