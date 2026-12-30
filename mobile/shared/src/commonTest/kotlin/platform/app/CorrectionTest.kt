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
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.runBlocking
import platform.app.account.Session
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.LOCATION
import platform.app.correcting.Correctable
import platform.app.correcting.CorrectedThing
import platform.app.correcting.PlaceCorrection
import platform.app.correcting.correctableNear
import platform.app.files.tolerantJson
import platform.app.holemap.Cell
import platform.app.holemap.Danger
import platform.app.holemap.DangerType
import platform.app.holemap.Landmark
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.holemap.SavedMap
import platform.app.location.Access
import platform.app.maps.MapPlace
import platform.app.riding.Fix
import platform.app.riding.LocationSource
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

@OptIn(ExperimentalTestApi::class)
class CorrectionTest : ScreenTest() {
    private val hole = Place(23.78, 90.405)
    private val holeId = "01a2bff8-0000-7000-8000-000000000001"
    private val fixes = MutableSharedFlow<Fix>(replay = 1)
    private val source =
        object : LocationSource {
            override fun fixes(every: Duration): Flow<Fix> = fixes
        }
    private val map = HandMap()
    private val sent = mutableListOf<PlaceCorrection>()
    private var refusal: String? = null
    private var elapsed = 100.seconds

    private fun ComposeUiTest.open(isSignedIn: Boolean = true) {
        val safe = MemoryStorage()
        val evidence = FakeEvidence()
        val answer: Answer = {
            when (it.url.encodedPath.substringAfterLast('/')) {
                "hole-map" -> {
                    json(phoneSamples.getValue("hole-map"))
                }

                "cells" -> {
                    json(phoneSamples.getValue("cells"))
                }

                "danger-types" -> {
                    json(phoneSamples.getValue("danger-types"))
                }

                "corrections" -> {
                    val code = refusal
                    if (code == null) {
                        sent += tolerantJson.decodeFromString<PlaceCorrection>(it.body.toByteArray().decodeToString())
                        json("{}")
                    } else {
                        json(
                            """{ "errors": [{ "code": "$code", "details": { "metres": 200 } }] }""",
                            HttpStatusCode.BadRequest,
                        )
                    }
                }

                else -> {
                    evidence.answer(this, it)
                }
            }
        }
        if (isSignedIn) runBlocking { Session(safe, fakeServer(answer = answer)).signIn(emptyMap()) }
        val device =
            fakeDevice(
                safeStorage = safe,
                location = FakeLocation(Access.Exact),
                maps = mapOf("google" to map),
                locations = source,
                elapsed = { elapsed },
                answer = answer,
            )
        device.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), true, "en")
        setContent { App(device) }
        waitForIdle()
        val parts = runBlocking { device.open() }
        waitUntil(timeoutMillis = 10_000) {
            parts.holeMap.copy.value.dangers
                .isNotEmpty()
        }
        press("Correct a place")
    }

    private fun ComposeUiTest.stand(
        place: Place = hole.moved(0.0, 20.0),
        kmh: Double = 0.0,
    ) {
        fixes.tryEmit(Fix(place, 6.0, elapsed, kmh / 3.6))
        elapsed += 3.seconds
        mainClock.advanceTimeBy(1000)
        waitForIdle()
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.pull(place: Place) {
        map.move(MapPlace(place.latitude, place.longitude, 18.0))
        waitForIdle()
    }

    private fun ComposeUiTest.sendButton() = onNodeWithText("Send the correction")

    @Test
    fun a_hole_is_moved_with_the_map_and_sent_to_the_team() =
        runComposeUiTest {
            open()
            onNodeWithText("Finding your place.").assertExists()
            stand()
            press("Pothole")
            sendButton().assertIsNotEnabled()
            val right = hole.moved(0.0, 30.0)
            pull(right)
            press("Send the correction")

            val correction = sent.single()
            assertEquals(CorrectedThing.Danger to holeId, correction.thing to correction.subjectId)
            assertEquals(right.latitude to right.longitude, correction.latitude to correction.longitude)
            assertNull(correction.name)
            onNodeWithText("Thank you.", substring = true).assertExists()
            press("Back to the map")
            onNodeWithText("Correct a place").assertExists()
        }

    @Test
    fun a_hole_can_be_on_the_other_side_at_the_same_place() =
        runComposeUiTest {
            open()
            stand()
            press("Pothole")
            press("It is on the other side of the road")
            onNode(hasText("Note, if you want") and hasSetTextAction())
                .performScrollTo()
                .performTextInput("By the gate")
            press("Send the correction")

            val correction = sent.single()
            assertEquals(true to "By the gate", correction.otherSide to correction.note)
            assertEquals(hole.latitude to hole.longitude, correction.latitude to correction.longitude)
        }

    @Test
    fun a_missing_landmark_needs_a_name() =
        runComposeUiTest {
            open()
            stand()
            press("A landmark is missing")
            sendButton().assertIsNotEnabled()
            onNode(
                hasText("Name of the landmark") and hasSetTextAction(),
            ).performScrollTo().performTextInput(" Invented Gate ")
            press("Send the correction")

            assertEquals(CorrectedThing.NewLandmark to "Invented Gate", sent.single().let { it.thing to it.name })
            assertNull(sent.single().subjectId)
        }

    @Test
    fun a_refusal_is_shown_and_the_words_stay() =
        runComposeUiTest {
            open()
            stand()
            press("Pothole")
            pull(hole.moved(0.0, 500.0))
            refusal = "corrections.too_far"
            press("Send the correction")

            onNodeWithText("at most 200 metres away", substring = true).assertExists()
            sendButton().performScrollTo().assertIsEnabled()
        }

    @Test
    fun nothing_can_be_corrected_while_moving_or_without_an_account() =
        runComposeUiTest {
            open(isSignedIn = false)
            stand()
            onNodeWithText("Sign in to correct a place.").assertExists()
            stand(kmh = 10.0)
            onNodeWithText("A landmark is missing").assertDoesNotExist()
        }

    @Test
    fun far_away_only_a_missing_landmark_can_be_told() =
        runComposeUiTest {
            open()
            stand(hole.moved(0.0, 5000.0))
            onNodeWithText("There is no known danger or landmark near you.").assertExists()
        }

    @Test
    fun the_nearest_come_first_and_ended_or_far_ones_are_left_out() {
        val now = Instant.parse("2027-01-01T04:00:00Z")
        val near = Danger("near", "pothole", hole.latitude, hole.longitude)
        val ended = near.copy(id = "ended", endsAt = now - 1.seconds)
        val far = hole.moved(0.0, 900.0).let { near.copy(id = "far", latitude = it.latitude, longitude = it.longitude) }
        val tower = hole.moved(0.0, 50.0).let { Landmark("tower", "Invented Tower", it.latitude, it.longitude) }
        val copy =
            MapCopy(
                SavedMap(types = listOf(DangerType("pothole", true, false, emptyMap()))),
                mapOf("a" to Cell("a", "1", listOf(far, ended, near), landmarks = listOf(tower))),
            )

        assertEquals(
            listOf(Correctable.OfLandmark(tower), Correctable.OfDanger(near)),
            copy.correctableNear(hole.moved(0.0, 40.0), 300.0, now).map { it.first },
        )
    }

    @Test
    fun a_landmark_can_get_another_name_at_the_same_place() =
        runComposeUiTest {
            open()
            stand(Place(23.781, 90.401))
            val name = "Invented Tower"
            press(name)
            sendButton().assertIsNotEnabled()
            onNode(hasText(name) and hasSetTextAction()).performScrollTo().performTextReplacement("Invented Gate")
            press("Send the correction")
            assertEquals(CorrectedThing.Landmark to "Invented Gate", sent.single().let { it.thing to it.name })
        }
}
