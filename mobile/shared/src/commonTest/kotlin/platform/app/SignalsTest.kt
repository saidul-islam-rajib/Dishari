package platform.app

import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.advanceUntilIdle
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import platform.app.holemap.DangerType
import platform.app.holemap.DangerWords
import platform.app.holemap.MapCopy
import platform.app.holemap.SavedMap
import platform.app.riding.RideNews
import platform.app.riding.Warning
import platform.app.riding.WarningKind
import platform.app.settings.Preferences
import platform.app.signals.Beep
import platform.app.signals.Delivery
import platform.app.signals.NoVibration
import platform.app.signals.NoVoice
import platform.app.signals.SignalWay
import platform.app.signals.Signals
import platform.app.signals.Tune
import platform.app.signals.Vibration
import platform.app.signals.Voice
import kotlin.math.abs
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

open class FakeVoice(
    override var canSpeak: Boolean = true,
    var startsInTime: Boolean = true,
    var canBeep: Boolean = true,
    var readiesInTime: Boolean = true,
) : Voice {
    override var isReady = false
    val heard = mutableListOf<String>()

    override fun prepare(language: String) {
        heard += "ready $language"
        isReady = readiesInTime
    }

    override suspend fun say(
        text: String,
        within: Duration,
    ): Boolean {
        assertEquals(1.seconds, within)
        if (startsInTime) heard += text
        return startsInTime
    }

    override fun beep(): Boolean {
        if (canBeep) heard += "beep"
        return canBeep
    }

    override fun release() {
        heard += "off"
    }

    override fun beLoud(share: Double) {
        heard += "loud $share"
    }

    override fun beNormal() {
        heard += "normal"
    }
}

class FakeVibration(
    override val isPossible: Boolean = true,
) : Vibration {
    val felt = mutableListOf<List<Duration>>()

    override fun vibrate(onAndOff: List<Duration>) {
        felt += onAndOff
    }
}

fun fakeSignals(
    voice: Voice = NoVoice,
    vibration: Vibration = NoVibration,
    ways: Set<SignalWay> = setOf(SignalWay.Voice),
    preferences: MutableStateFlow<Preferences> = MutableStateFlow(Preferences(language = "en", signals = ways)),
) = Signals(
    voice,
    vibration,
    MutableStateFlow(builtInSettings()),
    preferences,
    MutableStateFlow(MapCopy(SavedMap(types = spokenTypes))),
    { "text of $it" },
) { preferences.value.language ?: "en" }

private val spokenTypes =
    listOf(
        DangerType(
            "pothole",
            true,
            false,
            mapOf(
                "en" to DangerWords("Pothole", "Pothole ahead", "Several potholes ahead"),
                "bn" to DangerWords("গর্ত", "সামনে গর্ত"),
            ),
        ),
        DangerType("speed_breaker", true, true, mapOf("en" to DangerWords("Speed breaker", "Speed breaker ahead"))),
        DangerType("silent", true, true, emptyMap()),
    )

@OptIn(ExperimentalCoroutinesApi::class)
class SignalsTest : ScreenTest() {
    private val voice = FakeVoice()
    private val vibration = FakeVibration()
    private val long = 600.milliseconds
    private val short = 150.milliseconds
    private val pause = 200.milliseconds

    private fun warning(
        kind: WarningKind = WarningKind.Full,
        type: String = "pothole",
        isSeveral: Boolean = false,
    ) = Warning(type, isSeveral, kind, 100.0, setOf("a"))

    @Test
    fun a_new_rider_hears_the_voice_and_feels_nothing() =
        runTest {
            val signals = fakeSignals(voice, vibration)
            signals.play(warning())
            signals.play(warning(isSeveral = true))
            signals.play(warning(WarningKind.Repeat))
            assertEquals(listOf("Pothole ahead", "Several potholes ahead", "beep"), voice.heard)
            assertTrue(vibration.felt.isEmpty())
        }

    @Test
    fun an_alarm_is_heard_and_felt_whatever_the_rider_chose() =
        runTest {
            val signals = fakeSignals(voice, vibration, setOf(SignalWay.Text))
            signals.alarm("question")
            assertEquals(listOf("ready en", "loud 0.8", "text of question"), voice.heard)
            assertEquals(listOf(listOf(long, pause, long, pause, long)), vibration.felt)
            signals.rest()
            assertEquals(listOf("normal", "off"), voice.heard.takeLast(2))
        }

    @Test
    fun an_alarm_beeps_without_speech_and_vibrates_during_a_call() =
        runTest {
            voice.canSpeak = false
            fakeSignals(voice, vibration).alarm("question")
            assertEquals("beep", voice.heard.last())
            voice.canBeep = false
            fakeSignals(voice, vibration).alarm("question")
            assertEquals(2, vibration.felt.size)
        }

    @Test
    fun an_alarm_during_a_ride_leaves_the_voice_ready() =
        runTest {
            val signals = fakeSignals(voice, vibration)
            backgroundScope.launch { signals.keepReady() }
            runCurrent()
            signals.alarm("question")
            signals.rest()
            assertEquals(listOf("ready en", "loud 0.8", "text of question", "normal"), voice.heard)
        }

    @Test
    fun a_late_danger_gives_one_short_vibration_and_no_sound() =
        runTest {
            fakeSignals(voice, vibration).play(warning(WarningKind.Late))
            assertEquals(listOf(listOf(short)), vibration.felt)
            assertTrue(voice.heard.isEmpty())
            fakeSignals(voice, NoVibration).play(warning(WarningKind.Late))
            assertTrue(voice.heard.isEmpty())
        }

    @Test
    fun levels_feel_different() =
        runTest {
            val signals = fakeSignals(voice, vibration, setOf(SignalWay.Vibration))
            signals.play(warning())
            signals.play(warning(type = "speed_breaker"))
            signals.play(warning(WarningKind.Repeat))
            assertEquals(
                listOf(listOf(long, pause, long, pause, long), listOf(short, pause, short), listOf(short)),
                vibration.felt,
            )
            assertTrue(voice.heard.isEmpty())
        }

    @Test
    fun every_way_works_alone_and_together() =
        runTest {
            val signals = fakeSignals(voice, vibration, SignalWay.entries.toSet())
            val written = mutableListOf<String>()
            backgroundScope.launch { signals.texts.collect { written += it } }
            runCurrent()
            signals.play(warning())
            runCurrent()
            assertEquals(listOf("Pothole ahead"), written)
            assertEquals(listOf("Pothole ahead"), voice.heard)
            assertEquals(1, vibration.felt.size)
        }

    @Test
    fun without_a_voice_or_with_a_late_one_it_beeps() =
        runTest {
            voice.canSpeak = false
            fakeSignals(voice).play(warning())
            voice.canSpeak = true
            voice.startsInTime = false
            fakeSignals(voice).play(warning())
            assertEquals(listOf("beep", "beep"), voice.heard)
        }

    @Test
    fun a_phone_that_can_make_no_sound_vibrates_once_for_each_warning() =
        runTest {
            voice.canSpeak = false
            voice.canBeep = false
            fakeSignals(voice, vibration).play(warning())
            fakeSignals(voice, vibration).play(warning(WarningKind.Repeat))
            assertEquals(listOf(listOf(long, pause, long, pause, long), listOf(short)), vibration.felt)
            fakeSignals(voice, vibration, SignalWay.entries.toSet()).play(warning())
            assertEquals(3, vibration.felt.size)
        }

    @Test
    fun a_choice_that_cannot_work_here_becomes_the_voice() =
        runTest {
            fakeSignals(voice, FakeVibration(false), setOf(SignalWay.Vibration)).play(warning())
            fakeSignals(voice, vibration, emptySet()).play(warning())
            assertEquals(listOf("Pothole ahead", "Pothole ahead"), voice.heard)
        }

    @Test
    fun it_speaks_the_chosen_language_or_english() =
        runTest {
            val chosen = MutableStateFlow(Preferences(language = "bn"))
            val signals = fakeSignals(voice, preferences = chosen)
            backgroundScope.launch { signals.keepReady() }
            runCurrent()
            signals.play(warning(isSeveral = true))
            signals.play(warning(type = "speed_breaker"))
            signals.play(warning(type = "silent"))
            signals.play(warning(type = "unknown"))
            chosen.value = Preferences(language = "bn", signals = setOf(SignalWay.Voice, SignalWay.Text))
            runCurrent()
            chosen.value = Preferences(language = "en")
            runCurrent()
            signals.release()
            assertEquals(listOf("ready bn", "সামনে গর্ত", "Speed breaker ahead", "ready en", "off"), voice.heard)
        }

    @Test
    fun a_test_wakes_the_voice_and_lets_it_rest_again() =
        runTest {
            fakeSignals(voice).tryOut("Test")
            assertEquals(listOf("ready en", "Test", "off"), voice.heard)
        }

    @Test
    fun a_test_with_a_voice_that_never_gets_ready_beeps() =
        runTest {
            voice.readiesInTime = false
            voice.canSpeak = false
            fakeSignals(voice).tryOut("Test")
            assertEquals(listOf("ready en", "beep", "off"), voice.heard)
        }

    @Test
    fun a_test_leaves_a_voice_that_is_in_use_alone() =
        runTest {
            val signals = fakeSignals(voice)
            backgroundScope.launch { signals.keepReady() }
            runCurrent()
            signals.tryOut("Test")
            assertEquals(listOf("ready en", "Test"), voice.heard)
            assertFalse(signals.hasNoVoice)
            voice.canSpeak = false
            assertTrue(signals.hasNoVoice)
        }

    @Test
    fun a_ride_that_starts_during_a_test_keeps_its_voice() =
        runTest {
            val signals = fakeSignals(voice)
            launch { signals.tryOut("Test") }
            runCurrent()
            backgroundScope.launch { signals.keepReady() }
            advanceUntilIdle()
            assertFalse("off" in voice.heard)
        }

    @Test
    fun it_knows_whether_the_rider_got_the_warning() =
        runTest {
            val calm = FakeVibration(false)
            assertEquals(Delivery.Given, fakeSignals(voice, calm).play(warning()))
            assertEquals(Delivery.Given, fakeSignals(voice, calm).play(warning(WarningKind.Repeat)))
            assertEquals(Delivery.Lost, fakeSignals(voice, calm).play(warning(WarningKind.Late)))
            assertEquals(Delivery.Lost, fakeSignals(voice, calm).play(warning(type = "silent")))
            assertEquals(Delivery.Lost, fakeSignals(voice, calm).play(warning(type = "unknown")))
            voice.startsInTime = false
            assertEquals(Delivery.Replaced, fakeSignals(voice, calm).play(warning()))
            voice.canBeep = false
            assertEquals(Delivery.Replaced, fakeSignals(voice, vibration).play(warning()))
            assertEquals(Delivery.Lost, fakeSignals(voice, calm).play(warning()))
            assertEquals(Delivery.Lost, fakeSignals(voice, calm).play(warning(WarningKind.Repeat)))
            val both = setOf(SignalWay.Voice, SignalWay.Text)
            assertEquals(Delivery.Given, fakeSignals(voice, calm, both).play(warning()))
            assertEquals(
                Delivery.Given,
                fakeSignals(voice, calm, setOf(SignalWay.Text)).play(warning(WarningKind.Repeat)),
            )
            assertEquals(Delivery.Given, fakeSignals(voice, vibration, SignalWay.entries.toSet()).play(warning()))
        }

    @Test
    fun news_of_the_ride_uses_the_chosen_way() =
        runTest {
            fakeSignals(voice, vibration).tellNews(RideNews.Paused)
            fakeSignals(voice, vibration, setOf(SignalWay.Vibration)).tellNews(RideNews.Back)
            assertEquals(listOf("text of app.news_paused"), voice.heard)
            assertEquals(listOf(listOf(short)), vibration.felt)
        }

    @Test
    fun a_phone_without_voice_and_motor_stays_calm() =
        runTest {
            val signals = fakeSignals()
            NoVoice.prepare("en")
            signals.play(warning())
            NoVoice.say("a", 1.seconds)
            NoVibration.vibrate(emptyList())
            signals.release()
            assertFalse(NoVoice.canSpeak)
        }

    @Test
    fun the_beep_is_short_loud_and_starts_and_ends_softly() {
        assertEquals(Tune.RATE / 4, Beep.samples.size)
        assertEquals(0, Beep.samples.first())
        assertTrue(abs(Beep.samples.last().toInt()) < 3000)
        assertTrue(Beep.samples.maxOf { it.toInt() } > 28_000)
        assertEquals("RIFF", Beep.wave.decodeToString(0, 4))
        assertEquals(44 + Beep.samples.size * 2, Beep.wave.size)
        assertEquals(Beep.samples[100].toInt(), (Beep.wave[244].toInt() and 0xFF) or (Beep.wave[245].toInt() shl 8))
    }
}
