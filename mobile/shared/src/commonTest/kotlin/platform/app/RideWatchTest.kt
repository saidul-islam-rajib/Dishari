package platform.app

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.flow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.currentTime
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.LOCATION
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.location.Access
import platform.app.riding.Fix
import platform.app.riding.LocationSource
import platform.app.riding.NoBackground
import platform.app.riding.NoLocations
import platform.app.riding.RideBackground
import platform.app.riding.RideKeeper
import platform.app.riding.RideRun
import platform.app.riding.RideWatch
import platform.app.riding.SelfStart
import platform.app.storage.MemoryStorage
import platform.app.support.SharedWork
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.minutes

class FakeBackground(
    first: SelfStart = SelfStart.NotAllowed,
) : RideBackground {
    override val selfStart = MutableStateFlow(first)
    val calls = mutableListOf<String>()

    override fun refresh() = Unit

    override fun askSelfStart() {
        selfStart.value = SelfStart.On
    }

    override fun keepReady() {
        calls += "ready"
    }

    override fun rest() {
        calls += "rest"
    }
}

@OptIn(ExperimentalCoroutinesApi::class, ExperimentalTestApi::class)
class RideWatchTest : ScreenTest() {
    private val start = Place(23.8, 90.4)
    private val settings by lazy { MutableStateFlow(builtInSettings()) }

    private fun TestScope.keeper() =
        RideKeeper(settings, MutableStateFlow(MapCopy()), MemoryStorage(), { currentTime.milliseconds })

    private fun TestScope.riding(seconds: Int) =
        LocationSource { every ->
            flow {
                repeat(seconds) {
                    val at = currentTime.milliseconds
                    emit(Fix(start.moved(0.0, currentTime / 100.0), 4.0, at, 10.0, direction = 0.0))
                    delay(every)
                }
            }
        }

    @Test
    fun waiting_ends_after_a_while_without_a_ride() =
        runTest {
            val watch = RideWatch(keeper(), NoLocations, settings, fakeSignals())
            val job = launch { watch.run() }
            advanceTimeBy(14.minutes)
            assertTrue(job.isActive)
            watch.waitLonger()
            advanceTimeBy(14.minutes)
            assertTrue(job.isActive)
            advanceTimeBy(2.minutes)
            assertFalse(job.isActive)
        }

    @Test
    fun a_ride_keeps_the_watch_going_and_it_waits_again_after_the_ride() =
        runTest {
            val rides = keeper()
            val job = launch { RideWatch(rides, riding(3600), settings, fakeSignals()).run() }
            advanceTimeBy(30.minutes)
            assertNotNull(rides.now.value)
            assertTrue(job.isActive)
            advanceTimeBy(30.minutes + 21.minutes)
            assertNull(rides.now.value)
            assertTrue(job.isActive)
            advanceTimeBy(16.minutes)
            assertFalse(job.isActive)
        }

    @Test
    fun the_voice_is_ready_during_the_watch_and_off_afterwards() =
        runTest {
            val voice = FakeVoice()
            val job = launch { RideWatch(keeper(), NoLocations, settings, fakeSignals(voice)).run() }
            runCurrent()
            assertEquals(listOf("ready en"), voice.heard)
            job.cancel()
            runCurrent()
            assertEquals(listOf("ready en", "off"), voice.heard)
        }

    @Test
    fun positions_are_asked_for_again_when_the_phone_stopped_giving_them() =
        runTest {
            var asked = 0
            val source =
                LocationSource {
                    asked++
                    NoLocations.fixes(it)
                }
            val watch = RideWatch(keeper(), source, settings, fakeSignals())
            backgroundScope.launch { watch.run() }
            runCurrent()
            watch.waitLonger()
            runCurrent()
            assertEquals(2, asked)
        }

    @Test
    fun shared_work_runs_once_and_the_next_one_takes_over() =
        runTest {
            var running = 0
            val work =
                SharedWork {
                    running++
                    try {
                        delay(1.minutes)
                    } finally {
                        running--
                    }
                }
            val first = launch { work.run() }
            val second = launch { work.run() }
            runCurrent()
            assertEquals(1, running)
            first.cancel()
            runCurrent()
            assertEquals(1, running)
            second.cancel()
            runCurrent()
            assertEquals(0, running)
        }

    @Test
    fun a_run_starts_once_waits_longer_and_stops() =
        runTest {
            val device = fakeDevice()
            val run = RideRun(backgroundScope) { device.open() }
            assertFalse(run.isRunning)
            run.stop()
            run.start()
            device.open()
            runCurrent()
            assertTrue(run.isRunning)
            run.start()
            run.stop()
            runCurrent()
            assertFalse(run.isRunning)
            run.start()
            assertTrue(run.isRunning)
        }

    @Test
    fun the_app_gets_ready_only_with_a_yes_and_the_exact_location() {
        val background = FakeBackground()
        val exact = fakeDevice(location = FakeLocation(Access.Exact), background = background)
        exact.prepareRide()
        assertEquals(listOf("rest"), background.calls)
        exact.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), true, "en")
        exact.prepareRide()
        assertEquals("ready", background.calls.last())

        val rough = FakeBackground()
        fakeDevice(location = FakeLocation(Access.Rough), background = rough).prepareRide()
        assertEquals(listOf("rest"), rough.calls)
    }

    private fun acceptedDevice(background: RideBackground) =
        fakeDevice(location = FakeLocation(Access.Exact), background = background).also {
            it.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), true, "en")
        }

    @Test
    fun self_start_says_why_and_asks() =
        runComposeUiTest {
            val background = FakeBackground()
            setContent { App(acceptedDevice(background)) }
            openSettings()
            onNodeWithText("even when it is closed or not in use", substring = true).assertExists()
            onNodeWithText("Let it start by itself").performScrollTo().performClick()
            onNodeWithText("On. When you ride off", substring = true).assertExists()
            onNodeWithText("Let it start by itself").assertDoesNotExist()
            assertEquals("ready", background.calls.last())
        }

    @Test
    fun a_phone_that_cannot_start_by_itself_says_so() =
        runComposeUiTest {
            setContent { App(acceptedDevice(NoBackground)) }
            openSettings()
            onNodeWithText("Open the app before each ride", substring = true).assertExists()
            onNodeWithText("Let it start by itself").assertDoesNotExist()
        }
}
