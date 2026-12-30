package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpMethod
import io.ktor.http.encodedPath
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import platform.app.account.Session
import platform.app.collecting.Motion
import platform.app.emergency.SecretSign
import platform.app.emergency.SecretSignal
import platform.app.emergency.ShakeFinder
import platform.app.emergency.ShakeRules
import platform.app.emergency.ShakeWatch
import platform.app.emergency.VolumeKeys
import platform.app.settings.Preferences
import platform.app.signals.Siren
import platform.app.signals.SirenTune
import platform.app.storage.MemoryStorage
import platform.app.support.PhonePart
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.sin
import kotlin.random.Random
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

private class FakeKeys : VolumeKeys {
    override val exist = true
    override val presses = MutableSharedFlow<Unit>(extraBufferCapacity = 100)
}

@OptIn(ExperimentalTestApi::class, ExperimentalCoroutinesApi::class)
class HelpSignalsTest : ScreenTest() {
    private val rules = ShakeRules.from(builtInSettings())
    private val safe = MemoryStorage()
    private val storage = MemoryStorage()
    private val motions = MutableSharedFlow<Motion>(extraBufferCapacity = 10_000)
    private val keys = FakeKeys()
    private val voice = SirenVoice()
    private val sent = mutableListOf<String>()
    private val sms = FakeSms()
    private var elapsed = 100.seconds

    private class SirenVoice : FakeVoice() {
        var isSounding = false
        var canSound = true

        override fun startSiren() = canSound.also { isSounding = it }

        override fun stopSiren() {
            isSounding = false
        }
    }

    private val answer: Answer = { request ->
        val path = request.url.encodedPath.removePrefix("/api/")
        if (path.startsWith("support/alerts") && request.method == HttpMethod.Post) {
            sent += request.body.toByteArray().decodeToString()
        }
        when (path) {
            "accounts/connect/token" -> {
                json("""{ "access_token": "a", "refresh_token": "r" }""")
            }

            "support/alerts" -> {
                json("""{ "id": "x", "messages": [] }""")
            }

            "support/contacts" -> {
                json(
                    """[{ "id": "c1", "name": "Tuli", "number": "+8801800000000", "state": "Agreed" }]""",
                )
            }

            else -> {
                json("{}")
            }
        }
    }

    private fun shaking(
        swings: Int = 8,
        strength: Double = 30.0,
        swing: Duration = 160.milliseconds,
        from: Duration = 100.seconds,
    ) = (0..(swing * swings / 10.milliseconds).toInt()).map {
        val at = 10.milliseconds * it
        Motion(from + at, strength * sin(PI * (at / swing)), 1.0, 9.8)
    }

    private fun finds(
        motions: List<Motion>,
        rules: ShakeRules = this.rules,
    ) = ShakeFinder(rules).let { finder -> motions.count(finder::take) }

    private fun ComposeUiTest.open(
        preferences: Preferences,
        isSignedIn: Boolean = true,
        missing: Set<PhonePart> = emptySet(),
    ): Parts {
        if (isSignedIn) runBlocking { Session(safe, fakeServer(answer = answer)).signIn(emptyMap()) }
        val device =
            fakeDevice(
                storage = storage,
                safeStorage = safe,
                motion = { motions },
                volumeKeys = keys,
                voice = voice,
                sms = sms,
                missing = missing,
                elapsed = { elapsed },
                answer = answer,
            )
        device.preferences.change(preferences)
        setContent { App(device) }
        waitForIdle()
        return runBlocking { device.open() }
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.tap(text: String) {
        onNode(hasText(text) and hasClickAction()).performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.shake() {
        shaking().forEach { assertTrue(motions.tryEmit(it)) }
        waitForIdle()
    }

    private fun ComposeUiTest.pass(seconds: Int) =
        repeat(seconds) {
            elapsed += 1.seconds
            mainClock.advanceTimeBy(1000)
            waitForIdle()
        }

    @Test
    fun three_times_to_and_fro_is_found_once() {
        assertEquals(1, finds(shaking()))
        assertEquals(0, finds(shaking(swings = 4)))
        assertEquals(0, finds(shaking(strength = 9.0)))
        assertEquals(0, finds(shaking(swing = 700.milliseconds)))
        assertEquals(0, finds(shaking(swing = 20.milliseconds, swings = 40)))
        assertEquals(0, finds(shaking() + shaking(), rules.copy(swings = 20)))
    }

    @Test
    fun a_dropped_phone_a_walk_and_a_hundred_bumpy_kilometres_start_nothing() {
        assertEquals(0, finds(DrawnRoad().drop(2.seconds).samples(5.seconds)))
        assertEquals(0, finds(shaking(swings = 200, strength = 12.0, swing = 250.milliseconds)))
        val random = Random(5)
        val found =
            (0 until 15).sumOf { part ->
                val road = DrawnRoad(100.seconds + 10.minutes * part, roughness = 2.0, seed = part)
                repeat(40) { road.hole((random.nextDouble() * 590).seconds, 10 + random.nextDouble() * 60) }
                repeat(10) { road.breaker((random.nextDouble() * 590).seconds, 15.0) }
                finds(road.samples(599.seconds))
            }
        assertEquals(0, found)
    }

    @Test
    fun the_phone_feels_only_when_wanted_and_never_during_a_ride() =
        runTest {
            val settings = MutableStateFlow(builtInSettings())
            val preferences = MutableStateFlow(Preferences())
            val isRiding = MutableStateFlow(false)
            val watch = ShakeWatch({ motions }, settings, preferences)
            backgroundScope.launch { watch.run(isRiding) }

            suspend fun listeners() = runCurrent().let { motions.subscriptionCount.value }
            assertEquals(0, listeners())
            preferences.value = Preferences(shakesForHelp = true)
            assertEquals(1, listeners())
            isRiding.value = true
            assertEquals(0, listeners())
            isRiding.value = false
            settings.value = builtInSettings(mapOf("shake.is_on" to "false"))
            assertEquals(0, listeners())
            settings.value = builtInSettings()
            preferences.value = Preferences()
            watch.trial.open()
            assertEquals(1, listeners())
            shaking().forEach(motions::tryEmit)
            runCurrent()
            assertTrue(watch.trial.isPassed.value)
            assertNull(watch.found.value)
        }

    @Test
    fun shaking_counts_down_then_tells_and_sounds_until_it_is_stopped() =
        runComposeUiTest {
            val parts = open(Preferences(shakesForHelp = true))
            shake()
            onNodeWithText("Do you need help?").assertExists()
            pass(11)
            waitUntil(timeoutMillis = 5_000) { sent.isNotEmpty() }
            assertTrue("\"Shake\"" in sent.single(), sent.single())
            assertTrue(voice.isSounding)
            press("Stop the siren")
            assertFalse(voice.isSounding)
            assertNotNull(parts.alerts.current.value)
        }

    @Test
    fun one_tap_stops_the_alert() =
        runComposeUiTest {
            open(Preferences(shakesForHelp = true))
            shake()
            pass(8)
            press("No, stop the alert")
            pass(10)
            assertTrue(sent.isEmpty())
            assertFalse(voice.isSounding)
            onNodeWithText("Report a danger").assertExists()
        }

    @Test
    fun without_the_siren_the_alert_is_silent() =
        runComposeUiTest {
            open(Preferences(shakesForHelp = true, hasSiren = false))
            shake()
            press("Send it now")
            pass(2)
            waitUntil(timeoutMillis = 5_000) { sent.isNotEmpty() }
            assertFalse(voice.isSounding)
        }

    @Test
    fun a_held_map_button_tells_in_secret_and_the_phone_shows_nothing() =
        runComposeUiTest {
            val parts = open(Preferences(secretSign = SecretSign.HoldMap))
            hold(1_000)
            assertTrue(sent.isEmpty())
            hold(3_500)
            waitUntil(timeoutMillis = 5_000) { sent.isNotEmpty() }
            assertTrue("\"Secret\"" in sent.single(), sent.single())
            assertNull(parts.alerts.current.value)
            onNodeWithText("Report a danger").assertExists()
            tap("SOS")
            onNodeWithText("Tell my contacts and the team").assertExists()
            assertFalse(voice.isSounding)
            assertTrue(voice.heard.isEmpty(), "${voice.heard}")
            assertTrue(sms.sent.isEmpty())
        }

    private fun ComposeUiTest.hold(milliseconds: Long) {
        onNode(hasText("Map") and hasClickAction()).performTouchInput {
            down(center)
            advanceEventTime(milliseconds)
            move()
        }
        mainClock.advanceTimeBy(milliseconds)
        onNode(hasText("Map") and hasClickAction()).performTouchInput { up() }
        waitForIdle()
    }

    @Test
    fun only_quick_presses_of_the_chosen_sign_count() =
        runTest {
            var raised = 0
            var now = 0.seconds
            val settings = MutableStateFlow(builtInSettings())
            val preferences = MutableStateFlow(Preferences(secretSign = SecretSign.VolumeDown))
            val signal = SecretSignal(keys, settings, preferences, { now }) { raised++ }
            backgroundScope.launch { signal.run() }
            runCurrent()

            fun press(
                times: Int,
                every: Duration,
            ) = repeat(times) {
                now += every
                keys.presses.tryEmit(Unit)
                runCurrent()
            }
            press(8, 2.seconds)
            assertEquals(0, raised)
            now += 10.seconds
            press(5, 300.milliseconds)
            assertEquals(1, raised)
            signal.hold()
            runCurrent()
            assertEquals(1, raised)
            signal.trial.open()
            press(5, 300.milliseconds)
            assertTrue(signal.trial.isPassed.value)
            signal.trial.close()
            settings.value = builtInSettings(mapOf("secret.is_on" to "false"))
            press(5, 300.milliseconds)
            settings.value = builtInSettings()
            preferences.value = Preferences()
            press(5, 300.milliseconds)
            assertEquals(1, raised)
        }

    @Test
    fun the_siren_stops_by_itself() =
        runTest {
            val siren = Siren(voice, MutableStateFlow(builtInSettings()))
            backgroundScope.launch { siren.run() }
            siren.start()
            siren.start()
            runCurrent()
            assertTrue(voice.isSounding)
            advanceTimeBy(5.minutes + 1.seconds)
            assertFalse(voice.isSounding || siren.isOn.value)
            assertEquals(listOf("loud 1.0", "normal"), voice.heard)
            voice.canSound = false
            siren.start()
            assertFalse(siren.isOn.value)
        }

    @Test
    fun the_siren_repeats_without_a_click() {
        assertEquals(0, SirenTune.samples.first())
        assertTrue(abs(SirenTune.samples.last().toInt()) < 6_000)
        assertTrue(SirenTune.samples.maxOf { it.toInt() } > 32_000)
    }

    @Test
    fun the_page_lets_a_person_choose_and_try() =
        runComposeUiTest {
            val parts = open(Preferences())
            tap("Help")
            press("Help signals")
            press("Ask for help by shaking")
            press("Try the shaking")
            shake()
            onNodeWithText("It works. Nobody was told.").assertExists()
            press("End the trial")
            press("Hear the siren")
            assertTrue(voice.isSounding)
            press("Stop the siren")
            press("Press volume down")
            press("Try the secret sign")
            repeat(5) { keys.presses.tryEmit(Unit) }
            waitForIdle()
            onNodeWithText("It works. Nobody was told.").assertExists()
            press("No secret sign")
            onNodeWithText("Try the secret sign").assertDoesNotExist()
            assertFalse(parts.silentSignal.trial.isOpen.value)
            assertTrue(sent.isEmpty())
        }

    @Test
    fun a_phone_without_movement_or_an_account_says_so() =
        runComposeUiTest {
            open(Preferences(), isSignedIn = false, missing = setOf(PhonePart.Motion))
            tap("Help")
            press("Help signals")
            onNodeWithText("Sign in first.", substring = true).assertExists()
            onNodeWithText("This phone can't feel movement.").assertExists()
            onNode(hasText("Ask for help by shaking") and hasClickAction()).assertIsNotEnabled()
        }
}
