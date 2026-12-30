package platform.app

import android.media.AudioManager
import android.os.Looper
import android.os.Vibrator
import android.speech.tts.TextToSpeech
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Deferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.runBlocking
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import org.robolectric.shadows.ShadowTextToSpeech
import platform.app.signals.AndroidVibration
import platform.app.signals.AndroidVoice
import java.util.Locale
import kotlin.math.ceil
import kotlin.test.BeforeTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNotNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

@RunWith(RobolectricTestRunner::class)
class AndroidSignalsTest {
    private val app = RuntimeEnvironment.getApplication()
    private val audio = shadowOf(app.getSystemService(AudioManager::class.java))
    private val looper = shadowOf(Looper.getMainLooper())
    private val voice = AndroidVoice(app)

    @BeforeTest
    fun turnUp() = app.getSystemService(AudioManager::class.java).setStreamVolume(AudioManager.STREAM_MUSIC, 5, 0)

    private fun open(status: Int = TextToSpeech.SUCCESS) {
        ShadowTextToSpeech.addLanguageAvailability(Locale.forLanguageTag("en"))
        voice.prepare("en")
        shadowOf(ShadowTextToSpeech.getLastTextToSpeechInstance()).onInitListener.onInit(status)
        looper.idle()
    }

    private fun say(): Deferred<Boolean> =
        CoroutineScope(Dispatchers.Main.immediate).async { voice.say("Pothole ahead", 1.seconds) }

    @Test
    fun `a warning is spoken over music and the music returns`() {
        open()
        assertTrue(voice.canSpeak)
        val said = say()
        looper.idle()

        assertTrue(said.isCompleted)
        assertEquals("Pothole ahead", shadowOf(ShadowTextToSpeech.getLastTextToSpeechInstance()).lastSpokenText)
        assertEquals(
            AudioManager.AUDIOFOCUS_GAIN_TRANSIENT_MAY_DUCK,
            assertNotNull(audio.lastAudioFocusRequest).durationHint,
        )
        assertNotNull(audio.lastAbandonedAudioFocusRequest)
    }

    @Test
    fun `a phone without a voice says so and still beeps`() {
        open(TextToSpeech.ERROR)
        assertFalse(voice.canSpeak)
        voice.beep()
        assertNotNull(audio.lastAudioFocusRequest)
        looper.idleFor(java.time.Duration.ofSeconds(1))
        assertNotNull(audio.lastAbandonedAudioFocusRequest)
    }

    @Test
    fun `sound turned down to zero counts as not heard`() {
        open()
        app.getSystemService(AudioManager::class.java).setStreamVolume(AudioManager.STREAM_MUSIC, 0, 0)
        assertFalse(voice.beep())
        val said = say()
        looper.idle()
        assertFalse(runBlocking { said.await() })
    }

    @Test
    fun `an alarm turns the sound up once and puts it back`() {
        val phone = app.getSystemService(AudioManager::class.java)
        val most = phone.getStreamMaxVolume(AudioManager.STREAM_MUSIC)
        voice.beLoud(0.8)
        assertEquals(ceil(most * 0.8).toInt(), phone.getStreamVolume(AudioManager.STREAM_MUSIC))
        voice.beLoud(1.0)
        voice.beNormal()
        assertEquals(5, phone.getStreamVolume(AudioManager.STREAM_MUSIC))
        voice.beLoud(0.1)
        voice.beNormal()
        assertEquals(5, phone.getStreamVolume(AudioManager.STREAM_MUSIC))
    }

    @Test
    fun `the siren starts without a voice and stops cleanly`() {
        assertTrue(voice.startSiren())
        assertTrue(voice.startSiren())
        voice.stopSiren()
        voice.stopSiren()
    }

    @Test
    fun `an unknown language has no voice`() {
        voice.prepare("bn")
        shadowOf(ShadowTextToSpeech.getLastTextToSpeechInstance()).onInitListener.onInit(TextToSpeech.SUCCESS)
        looper.idle()
        assertFalse(voice.canSpeak)
    }

    @Test
    fun `nothing is said before it is ready or after it is off`() {
        val early = say()
        looper.idle()
        assertTrue(early.isCompleted)
        voice.beep()
        open()
        voice.release()
        assertFalse(voice.canSpeak)
        assertTrue(shadowOf(ShadowTextToSpeech.getLastTextToSpeechInstance()).isShutdown)
    }

    private fun vibrate() = AndroidVibration(app).vibrate(listOf(600.milliseconds, 200.milliseconds, 600.milliseconds))

    @Test
    fun `the vibration follows the pattern`() {
        val motor = shadowOf(app.getSystemService(Vibrator::class.java))
        vibrate()
        assertTrue(motor.isVibrating)
        assertEquals(listOf(0L, 600L, 200L, 600L), motor.pattern.toList())
        motor.setHasVibrator(false)
        assertFalse(AndroidVibration(app).isPossible)
    }

    @Config(sdk = [28])
    @Test
    fun `an older phone vibrates too`() {
        vibrate()
        assertTrue(shadowOf(app.getSystemService(Vibrator::class.java)).isVibrating)
    }
}
