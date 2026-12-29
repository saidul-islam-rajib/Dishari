package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import kotlinx.io.files.Path
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.account.OwnRights
import platform.app.account.Session
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.Agreements
import platform.app.agreements.Answers
import platform.app.agreements.LOCATION
import platform.app.agreements.readAgreements
import platform.app.collecting.CollectState
import platform.app.collecting.Collecting
import platform.app.collecting.FilmCamera
import platform.app.collecting.FilmState
import platform.app.collecting.NoFilmCamera
import platform.app.collecting.NoMotion
import platform.app.collecting.RECORD_RIDES
import platform.app.collecting.RideRecorder
import platform.app.collecting.RideShelf
import platform.app.files.BuiltInFiles
import platform.app.holemap.Place
import platform.app.location.Access
import platform.app.riding.CalmPhone
import platform.app.riding.RideKeeper
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.seconds
import kotlin.uuid.Uuid

@OptIn(ExperimentalCoroutinesApi::class, ExperimentalTestApi::class)
class CollectingTest : ScreenTest() {
    private val storage = MemoryStorage()
    private val safe = MemoryStorage()
    private val camera = FakeFilmCamera()
    private val folder = Path(SystemTemporaryDirectory, "collecting-${Uuid.random()}")
    private val town = Place(23.8, 90.4)
    private var now = Replay.noon
    private var rights = """["$RECORD_RIDES"]"""
    private var isOnline = true
    private var asked = 0
    private val clock =
        object : Clock {
            override fun now() = this@CollectingTest.now
        }

    private val answer: Answer = { request ->
        when (request.url.encodedPath.removePrefix("/api/")) {
            "accounts/connect/token" -> {
                json("""{ "access_token": "a", "refresh_token": "r" }""")
            }

            "accounts/account/permissions" -> {
                asked++
                if (!isOnline) throw IOException("off")
                json(rights)
            }

            "accounts/sessions/sign-out" -> {
                json("{}", HttpStatusCode.OK)
            }

            else -> {
                json("{}")
            }
        }
    }

    private suspend fun signIn(): Session = Session(safe, fakeServer(answer = answer)).also { it.signIn(emptyMap()) }

    private fun collecting(
        answers: Answers = Answers(storage),
        given: Set<String> = setOf(RECORD_RIDES),
        version: Int = 1,
        place: Place? = town,
        camera: FilmCamera = this.camera,
        isLocated: Boolean = true,
    ) = Collecting(
        recorderWith(camera),
        MutableStateFlow(given),
        answers,
        Agreements(BuiltInFiles, listOf(rule(version), Agreement("location", AgreementKind.Consent, 1))),
        MutableStateFlow(builtInSettings()),
        { place },
        { isLocated },
        clock,
    )

    private fun recorderWith(camera: FilmCamera): RideRecorder {
        val settings = MutableStateFlow(builtInSettings())
        val rides = RideKeeper(settings, MutableStateFlow(mapWith(emptyList())), MemoryStorage(), { Duration.ZERO })
        return RideRecorder(camera, NoMotion, RideShelf(folder), rides, CalmPhone, settings, { Duration.ZERO })
    }

    private fun rule(version: Int = 1) =
        Agreement("filming-rules", AgreementKind.Terms, version, permission = RECORD_RIDES)

    private fun TestScope.follow(
        session: Session,
        storage: Storage = safe,
    ) = OwnRights(storage, session, retrySeconds = 10).also {
        backgroundScope.launch { it.keepFresh() }
        runCurrent()
    }

    @Test
    fun nothing_is_recorded_before_a_yes_to_the_rules() =
        runTest {
            val answers = Answers(storage)
            val collecting = collecting(answers)
            assertEquals(CollectState.RulesNeeded, collecting.findState())
            assertFalse(collecting.start())
            answers.give(rule(), false, "en")
            assertFalse(collecting.start())
            assertEquals(CollectState.RulesNeeded, collecting.findState())

            collecting.accept(rule(), "en")
            assertTrue(collecting.start())
            assertEquals(CollectState.Recording, collecting.findState())
            assertFalse(collecting.start())
            collecting.stop()
            assertEquals(CollectState.Ready, collecting.findState())
        }

    @Test
    fun changed_rules_are_asked_again_and_a_restart_forgets_no_answer() =
        runTest {
            collecting().accept(rule(), "en")
            assertEquals(CollectState.Ready, collecting().findState())
            val changed = collecting(version = 2)
            assertEquals(CollectState.RulesNeeded, changed.findState())
            assertFalse(changed.start())
            changed.accept(rule(2), "en")
            assertTrue(changed.start())
        }

    @Test
    fun only_staff_with_the_right_and_a_camera_can_collect() {
        assertEquals(CollectState.Hidden, collecting(given = setOf("reports.review")).findState())
        assertEquals(CollectState.Hidden, collecting(camera = NoFilmCamera).findState())
    }

    @Test
    fun a_recording_that_runs_can_be_ended_after_the_right_is_taken_away() =
        runTest {
            val rights = MutableStateFlow(setOf(RECORD_RIDES))
            val collecting =
                Collecting(
                    recorderWith(camera),
                    rights,
                    Answers(storage),
                    Agreements(BuiltInFiles, emptyList()),
                    MutableStateFlow(builtInSettings()),
                    { null },
                )
            assertTrue(collecting.start())
            rights.value = emptySet()
            assertEquals(CollectState.Recording, collecting.findState())
            collecting.stop()
            assertEquals(CollectState.Hidden, collecting.findState())
        }

    @Test
    fun it_does_not_start_in_the_dark_or_without_a_place() =
        runTest {
            collecting().accept(rule(), "en")
            assertEquals(CollectState.NoLocation, collecting(isLocated = false).findState())
            now = Replay.noon + 9.hours
            assertEquals(CollectState.TooDark, collecting().findState())
            assertFalse(collecting().start())
            assertEquals(CollectState.Ready, collecting(place = null).findState())
        }

    @Test
    fun without_the_right_to_the_camera_nothing_starts() =
        runTest {
            camera.isAllowed = false
            val collecting = collecting()
            collecting.accept(rule(), "en")
            assertFalse(collecting.start())
            assertEquals(CollectState.Ready, collecting.findState())
            assertEquals(FilmState.NotAllowed, collecting.film.value)
        }

    @Test
    fun the_rules_belong_to_the_right_and_not_to_the_first_use() =
        runTest {
            val agreements = BuiltInFiles.readAgreements()
            assertEquals(listOf("filming-rules"), agreements.all.filter { it.permission != null }.map { it.key })
            assertTrue(agreements.firstUse.none { it.permission != null })
        }

    @Test
    fun rights_are_kept_offline_and_forgotten_after_signing_out() =
        runTest {
            val session = signIn()
            assertEquals(setOf(RECORD_RIDES), follow(session).all.value)

            isOnline = false
            val later = OwnRights(safe, session, retrySeconds = 10)
            assertEquals(setOf(RECORD_RIDES), later.all.value)
            session.signOut()
            backgroundScope.launch { later.keepFresh() }
            runCurrent()
            assertTrue(later.all.value.isEmpty())
            assertTrue(OwnRights(safe, session, 10).all.value.isEmpty())
        }

    @Test
    fun rights_are_asked_again_after_a_lost_connection_and_every_hour() =
        runTest {
            isOnline = false
            val rights = follow(signIn())
            assertTrue(rights.all.value.isEmpty())
            isOnline = true
            advanceTimeBy(11.seconds)
            assertEquals(setOf(RECORD_RIDES), rights.all.value)
            this@CollectingTest.rights = "[]"
            advanceTimeBy(1.hours + 1.seconds)
            assertTrue(rights.all.value.isEmpty())
            assertEquals(3, asked)
        }

    @Test
    fun a_full_phone_still_uses_the_rights() =
        runTest {
            val full =
                object : Storage {
                    override fun read(name: String): String? = null

                    override fun write(
                        name: String,
                        value: String?,
                    ) = throw IOException("full")
                }
            assertEquals(setOf(RECORD_RIDES), follow(signIn(), full).all.value)
        }

    private fun ComposeUiTest.open(
        isStaff: Boolean = true,
        access: Access = Access.Exact,
    ): Device {
        if (isStaff) {
            runBlocking { signIn() }
            storage.write("own-rights", rights)
        }
        val device =
            fakeDevice(
                storage,
                safeStorage = safe,
                filmCamera = camera,
                shelf = RideShelf(folder),
                location = FakeLocation(access),
                answer = answer,
            )
        device.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), true, "en")
        setContent { App(device) }
        waitForIdle()
        return device
    }

    private fun ComposeUiTest.press(text: String) {
        onNodeWithText(text).performClick()
        waitForIdle()
    }

    @Test
    fun the_rules_are_shown_once_before_the_first_recording() =
        runComposeUiTest {
            val recorder = runBlocking { open().open() }.recorder
            onNodeWithText("Start collecting").performScrollTo()
            press("Start collecting")
            onNodeWithText("Rules for filming the road").assertExists()
            press("Not now")
            onNodeWithText("Rules for filming the road").assertDoesNotExist()
            assertFalse(recorder.isWanted.value)

            press("Start collecting")
            press("Yes, I agree")
            assertTrue(recorder.isWanted.value)
            onNodeWithText("Collecting. Touch nothing while you ride.").assertExists()
            press("Stop collecting")
            press("End ride")
            onNodeWithText("Start collecting").performScrollTo()
            press("Start collecting")
            onNodeWithText("Rules for filming the road").assertDoesNotExist()
            assertTrue(recorder.isWanted.value)
        }

    @Test
    fun a_refused_camera_is_explained() =
        runComposeUiTest {
            camera.isAllowed = false
            Answers(storage).give(rule(), true, "en")
            open()
            onNodeWithText("Start collecting").performScrollTo()
            press("Start collecting")
            onNodeWithText("The app may not use the camera", substring = true).assertExists()
        }

    @Test
    fun without_the_exact_place_the_card_says_what_is_missing() =
        runComposeUiTest {
            open(access = Access.Rough)
            onNodeWithText("To collect holes, let the app use your exact location first.").assertExists()
            onNodeWithText("Start collecting").assertDoesNotExist()
        }

    @Test
    fun a_rider_sees_nothing_of_it() =
        runComposeUiTest {
            open(isStaff = false)
            onNodeWithText("Start collecting").assertDoesNotExist()
        }
}
