package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertCountEquals
import androidx.compose.ui.test.onAllNodesWithContentDescription
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.toByteArray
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
import platform.app.account.Session
import platform.app.files.BuiltInFiles
import platform.app.files.tolerantJson
import platform.app.holemap.Danger
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.Pass
import platform.app.riding.PassNotes
import platform.app.riding.PassResult
import platform.app.riding.RideKeeper
import platform.app.riding.Warning
import platform.app.riding.WarningKind
import platform.app.riding.WrongWarning
import platform.app.riding.WrongWarnings
import platform.app.riding.writeAgo
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import platform.app.texts.readTexts
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

@OptIn(ExperimentalCoroutinesApi::class, ExperimentalTestApi::class)
class WrongWarningsTest : ScreenTest() {
    private val storage = MemoryStorage()
    private val safe = MemoryStorage()
    private val received = mutableListOf<WrongWarning>()
    private var isOnline = true
    private var refusal: Pair<HttpStatusCode, String>? = null
    private var passed = Duration.ZERO
    private val clock =
        object : Clock {
            override fun now() = Replay.noon + passed
        }

    private val answer: Answer = { request ->
        when (request.url.encodedPath.removePrefix("/api/")) {
            "accounts/connect/token" -> {
                json("""{ "access_token": "a", "refresh_token": "r" }""")
            }

            "evidence/warnings/wrong" -> {
                if (!isOnline) throw IOException("off")
                received += tolerantJson.decodeFromString<WrongWarning>(request.body.toByteArray().decodeToString())
                refusal?.let { (status, code) -> json("""{ "errors": [{ "code": "$code" }] }""", status) } ?: json("{}")
            }

            else -> {
                json("{}")
            }
        }
    }

    private suspend fun signIn(): Session = Session(safe, fakeServer(answer = answer)).also { it.signIn(emptyMap()) }

    private fun open(
        session: Session = Session(safe, fakeServer(answer = answer)),
        storage: Storage = this.storage,
    ) = WrongWarnings(storage, session, retrySeconds = 10, oldestDays = 7, clock = clock)

    private fun warning(vararg dangers: String) =
        Warning("pothole", dangers.size > 1, WarningKind.Full, 100.0, dangers.toSet())

    private fun TestScope.send(warnings: WrongWarnings) {
        backgroundScope.launch { warnings.keepSent() }
        runCurrent()
    }

    @Test
    fun a_tap_sends_every_hole_of_that_warning_once() =
        runTest {
            val warnings = open(signIn())
            warnings.note(warning("a", "b"))
            warnings.note(warning("a", "b"))
            passed = 5.minutes
            warnings.note(warning("c"))
            assertEquals(listOf(setOf("c"), setOf("a", "b")), warnings.recent().map { it.dangers })
            val wrong = warnings.recent().last()
            warnings.callWrong(wrong)
            warnings.callWrong(wrong)
            warnings.callWrong(warnings.recent().last())
            send(warnings)
            assertEquals(listOf(WrongWarning("a", Replay.noon), WrongWarning("b", Replay.noon)), received)
            assertTrue(
                warnings.notes.value.waiting
                    .isEmpty(),
            )
            assertEquals(listOf(false, true), warnings.recent().map { it.isWrong })
        }

    @Test
    fun without_a_warning_or_after_the_next_start_nothing_is_offered() {
        val warnings = open()
        assertTrue(warnings.recent().isEmpty())
        warnings.note(warning("a"))
        val old = warnings.recent().single()
        warnings.begin()
        assertTrue(warnings.recent().isEmpty())
        warnings.callWrong(old)
        assertTrue(
            warnings.notes.value.waiting
                .isEmpty(),
        )
        warnings.note(warning("b"))
        passed = 8.days
        assertTrue(warnings.recent().isEmpty())
    }

    @Test
    fun an_offline_tap_outlives_a_restart_and_the_next_ride() =
        runTest {
            val session = signIn()
            isOnline = false
            val first = open(session)
            first.note(warning("a"))
            first.callWrong(first.recent().single())
            send(first)
            assertTrue(received.isEmpty())
            first.begin()

            val second = open(session)
            isOnline = true
            assertEquals(
                1,
                second.notes.value.waiting.size,
            )
            advanceTimeBy(1.minutes)
            assertEquals("a", received.first().holeId)
            assertTrue(
                open(session)
                    .notes.value.waiting
                    .isEmpty(),
            )
        }

    @Test
    fun it_waits_for_an_account() =
        runTest {
            val session = Session(safe, fakeServer(answer = answer))
            val warnings = open(session)
            warnings.note(warning("a"))
            warnings.callWrong(warnings.recent().single())
            send(warnings)
            assertTrue(received.isEmpty())
            session.signIn(emptyMap())
            runCurrent()
            assertEquals(1, received.size)
        }

    @Test
    fun a_refused_one_is_dropped_and_a_limit_is_waited_for() =
        runTest {
            val warnings = open(signIn())
            listOf("a", "b", "c").forEach { warnings.note(warning(it)) }
            warnings.recent().reversed().forEach(warnings::callWrong)
            refusal = HttpStatusCode.BadRequest to "reports.wrong_time"
            backgroundScope.launch {
                warnings.notes.collect { notes ->
                    when (notes.waiting.size) {
                        2 -> refusal = HttpStatusCode.Forbidden to "misuse.blocked"
                        1 -> refusal = HttpStatusCode.TooManyRequests to "warnings.too_many"
                    }
                }
            }
            send(warnings)
            assertEquals(
                "c",
                warnings.notes.value.waiting
                    .single()
                    .holeId,
            )
            refusal = null
            advanceTimeBy(1.minutes)
            assertTrue(
                warnings.notes.value.waiting
                    .isEmpty(),
            )
        }

    @Test
    fun a_full_phone_and_a_very_long_ride_do_not_stop_the_warnings() {
        val full =
            object : Storage {
                override fun read(name: String): String? = null

                override fun write(
                    name: String,
                    value: String?,
                ) = throw IOException("full")
            }
        val warnings = open(storage = full)
        repeat(60) { warnings.note(warning("hole $it")) }
        assertEquals(50, warnings.recent().size)
        assertEquals(
            setOf("hole 59"),
            warnings.recent().first().dangers,
        )
    }

    @Test
    fun a_ride_notes_its_own_warnings_only() {
        val start = Place(23.8, 90.4)
        val hole = start.moved(0.0, 400.0).let { Danger("a", "pothole", it.latitude, it.longitude, 0) }
        val warnings = open()
        warnings.note(warning("before"))
        var now = 1000.seconds
        var metres = 0.0
        val rides =
            RideKeeper(
                MutableStateFlow(builtInSettings()),
                MutableStateFlow(mapWith(listOf(hole))),
                MemoryStorage(),
                { now },
                onStart = warnings::begin,
                onWarning = warnings::note,
            )
        repeat(60) {
            now += 1.seconds
            metres += 10
            rides.take(Fix(start.moved(0.0, metres), 4.0, now, 10.0, direction = 0.0))
            rides.check()
        }
        rides.stop()
        assertEquals(listOf(setOf("a")), warnings.recent().map { it.dangers })
    }

    private fun ComposeUiTest.show(
        count: Int,
        isSignedIn: Boolean,
        ago: Duration = 5.minutes,
    ) {
        if (isSignedIn) runBlocking { signIn() }
        val before = passed
        val written = WrongWarnings(storage, Session(safe, fakeServer(answer = answer)), 10, 7, SystemClockBefore(ago))
        repeat(count) { written.note(warning("hole $it")) }
        passed = before
        setContent { App(fakeDevice(storage, safeStorage = safe, answer = answer)) }
        waitForIdle()
    }

    private class SystemClockBefore(
        private val ago: Duration,
    ) : Clock {
        override fun now() = Clock.System.now() - ago
    }

    @Test
    fun one_tap_after_the_ride_is_enough() =
        runComposeUiTest {
            show(count = 1, isSignedIn = true)
            onNodeWithContentDescription("Wrong warning: Pothole, 5 minutes ago").performScrollTo().performClick()
            waitForIdle()
            onNodeWithText("The team checks this place", substring = true).assertExists()
            assertEquals("hole 0", received.single().holeId)
        }

    @Test
    fun many_warnings_are_opened_when_asked_and_a_guest_is_told_what_is_missing() =
        runComposeUiTest {
            show(count = 5, isSignedIn = false, ago = 3.hours)
            onAllNodesWithContentDescription("Wrong warning: Pothole, 3 hours ago").assertCountEquals(3)
            onNodeWithText("Show all 5").performScrollTo().performClick()
            waitForIdle()
            onAllNodesWithContentDescription("Wrong warning: Pothole, 3 hours ago").assertCountEquals(5)
            onAllNodesWithContentDescription("Wrong warning: Pothole, 3 hours ago")[0].performScrollTo().performClick()
            waitForIdle()
            onNodeWithText("Sign up on the Account page, so that the team gets it", substring = true).assertExists()
            assertTrue(received.isEmpty())
        }

    @Test
    fun the_list_waits_until_the_ride_ends() =
        runComposeUiTest {
            RideKeeper(
                MutableStateFlow(builtInSettings()),
                MutableStateFlow(mapWith(emptyList())),
                storage,
                { passed },
            ).start()
            show(count = 1, isSignedIn = true)
            onNodeWithText("Warnings on your last ride").assertDoesNotExist()
            onNodeWithText("End ride").performClick()
            waitForIdle()
            onNodeWithText("Warnings on your last ride").assertExists()
        }

    @Test
    fun a_right_warning_is_counted_on_the_phone_and_sent_to_nobody() =
        runComposeUiTest {
            PassNotes(storage, MutableStateFlow(builtInSettings())).run {
                begin()
                note(
                    listOf(
                        Pass("hole 0", "pothole", Clock.System.now(), PassResult.Warned),
                        Pass("hole 1", "pothole", Clock.System.now(), PassResult.WarnedLate),
                        Pass("hole 2", "pothole", Clock.System.now(), PassResult.OppositeSide),
                    ),
                )
            }
            show(count = 2, isSignedIn = true)
            onAllNodesWithContentDescription(
                "Right warning: Pothole, 5 minutes ago",
            )[1].performScrollTo().performClick()
            waitForIdle()
            onNodeWithText("Thank you. You said it was right.", substring = true).assertExists()
            assertTrue(received.isEmpty())

            onNodeWithText("What the app noted").performScrollTo().performClick()
            waitForIdle()
            onNodeWithText("You said: 1 right, 0 wrong. Not checked: 1.").assertExists()
            onNodeWithText("On the other side of the road: 1").assertExists()
            onNodeWithContentDescription("Back").performClick()
            waitForIdle()
            onNodeWithText("Warnings on your last ride").assertExists()
        }

    @Test
    fun a_ride_with_only_silent_passes_still_has_notes() =
        runComposeUiTest {
            PassNotes(storage, MutableStateFlow(builtInSettings())).run {
                begin()
                note(listOf(Pass("hole 2", "pothole", Clock.System.now(), PassResult.OtherLane)))
            }
            show(count = 0, isSignedIn = false)
            onNodeWithText("Warnings on your last ride").assertDoesNotExist()
            onNodeWithText("What the app noted").performScrollTo().performClick()
            waitForIdle()
            onNodeWithText("In another lane: 1").assertExists()
        }

    @Test
    fun time_is_told_in_minutes_then_hours_then_days() =
        runTest {
            val texts = BuiltInFiles.readTexts("en")
            assertEquals("just now", texts.writeAgo((-3).minutes))
            assertEquals("90 minutes ago", texts.writeAgo(90.minutes))
            assertEquals("2 hours ago", texts.writeAgo(2.hours))
            assertEquals("3 days ago", texts.writeAgo(72.hours))
        }

    @Test
    fun without_a_warning_nothing_is_shown() =
        runComposeUiTest {
            show(count = 0, isSignedIn = true)
            onNodeWithText("Warnings on your last ride").assertDoesNotExist()
        }
}
