package platform.app

import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.test.advanceUntilIdle
import kotlinx.coroutines.test.currentTime
import kotlinx.coroutines.test.runTest
import platform.app.signals.Beep
import platform.app.signals.CrashAnswers
import platform.app.signals.IosVibration
import platform.app.signals.IosVoice
import platform.app.signals.OKAY
import platform.app.signals.toData
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

@OptIn(ExperimentalCoroutinesApi::class)
class IosSignalsTest {
    private val pause = 200.milliseconds

    @Test
    fun nothing_sounds_before_it_is_ready_or_in_an_unknown_language() =
        runTest {
            val voice = IosVoice()
            assertFalse(voice.canSpeak)
            assertFalse(voice.say("Pothole ahead", 1.seconds))
            assertFalse(voice.beep())
            voice.prepare("xx")
            assertFalse(voice.canSpeak)
            voice.release()
            assertFalse(voice.beep())
        }

    @Test
    fun the_siren_can_be_stopped_at_any_time() {
        val voice = IosVoice()
        voice.stopSiren()
        voice.startSiren()
        voice.stopSiren()
        voice.stopSiren()
    }

    @Test
    fun the_beep_reaches_the_phone_whole() = assertEquals(Beep.wave.size.toULong(), Beep.wave.toData().length)

    @Test
    fun each_level_gives_its_own_number_of_buzzes() =
        runTest {
            val buzzes = mutableListOf<Long>()
            val vibration = IosVibration(this) { buzzes += currentTime }
            vibration.vibrate(listOf(pause, pause, pause, pause, pause))
            advanceUntilIdle()
            assertEquals(listOf(0L, 700L, 1400L), buzzes)
        }

    @Test
    fun only_the_okay_button_answers_the_question() {
        var count = 0
        val answers = CrashAnswers { count++ }
        answers.take("com.apple.UNNotificationDefaultActionIdentifier")
        assertEquals(0, count)
        answers.take(OKAY)
        assertEquals(1, count)
    }

    @Test
    fun a_newer_warning_replaces_the_older_one() =
        runTest {
            var count = 0
            val vibration = IosVibration(this) { count++ }
            vibration.vibrate(listOf(pause, pause, pause))
            vibration.vibrate(listOf(pause))
            advanceUntilIdle()
            assertEquals(1, count)
        }
}
