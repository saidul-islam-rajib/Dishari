package platform.app.signals

import android.content.Context
import android.media.AudioAttributes
import android.media.AudioFocusRequest
import android.media.AudioFormat
import android.media.AudioManager
import android.media.AudioTrack
import android.os.Handler
import android.os.Looper
import android.speech.tts.TextToSpeech
import android.speech.tts.UtteranceProgressListener
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.withTimeoutOrNull
import java.util.Locale
import kotlin.math.ceil
import kotlin.time.Duration

class AndroidVoice(
    private val context: Context,
) : Voice {
    private val audio = context.getSystemService(AudioManager::class.java)
    private val handler = Handler(Looper.getMainLooper())
    private val sound =
        AudioAttributes
            .Builder()
            .setUsage(AudioAttributes.USAGE_ASSISTANCE_NAVIGATION_GUIDANCE)
            .setContentType(AudioAttributes.CONTENT_TYPE_SPEECH)
            .build()
    private val quietOthers =
        AudioFocusRequest
            .Builder(AudioManager.AUDIOFOCUS_GAIN_TRANSIENT_MAY_DUCK)
            .setAudioAttributes(sound)
            .build()
    private val started = mutableMapOf<String, CompletableDeferred<Boolean>>()
    private var speech: TextToSpeech? = null
    private var beeper: AudioTrack? = null
    private var siren: AudioTrack? = null
    private var count = 0
    private var usualVolume: Int? = null

    override var canSpeak = false
        private set

    override var isReady = false
        private set

    private val isSilent: Boolean get() = audio.getStreamVolume(AudioManager.STREAM_MUSIC) == 0

    private val progress =
        object : UtteranceProgressListener() {
            override fun onStart(id: String) = settle(id, true)

            override fun onDone(id: String) = finish(id)

            @Deprecated("Needed by the system class")
            override fun onError(id: String) = finish(id)

            override fun onError(
                id: String,
                errorCode: Int,
            ) = finish(id)

            override fun onStop(
                id: String,
                interrupted: Boolean,
            ) = finish(id)
        }

    override fun prepare(language: String) {
        release()
        beeper = createPlayer(Beep)
        speech =
            TextToSpeech(context) { status ->
                handler.post {
                    if (status == TextToSpeech.SUCCESS) choose(language)
                    isReady = true
                }
            }
    }

    override suspend fun say(
        text: String,
        within: Duration,
    ): Boolean {
        val engine = speech?.takeUnless { isSilent } ?: return false
        val id = (++count).toString()
        val hasStarted = CompletableDeferred<Boolean>()
        started[id] = hasStarted
        audio.requestAudioFocus(quietOthers)
        val isTaken = engine.speak(text, TextToSpeech.QUEUE_FLUSH, null, id) == TextToSpeech.SUCCESS
        val isSaid = isTaken && withTimeoutOrNull(within) { hasStarted.await() } == true
        started.remove(id)

        if (!isSaid) {
            engine.stop()
            audio.abandonAudioFocusRequest(quietOthers)
        }
        return isSaid
    }

    override fun beep(): Boolean {
        val player = beeper?.takeIf { it.state == AudioTrack.STATE_INITIALIZED && !isSilent } ?: return false
        audio.requestAudioFocus(quietOthers)
        player.stop()
        player.reloadStaticData()
        player.play()
        handler.postDelayed(
            { audio.abandonAudioFocusRequest(quietOthers) },
            Beep.samples.size * MILLISECONDS / Tune.RATE,
        )
        return true
    }

    override fun startSiren(): Boolean {
        stopSiren()
        val player = createPlayer(SirenTune)

        if (player.state != AudioTrack.STATE_INITIALIZED) {
            player.release()
            return false
        }
        player.setLoopPoints(0, SirenTune.samples.size, FOREVER)
        player.play()
        siren = player
        return true
    }

    override fun stopSiren() {
        siren?.release()
        siren = null
    }

    override fun beLoud(share: Double) {
        val wanted = ceil(audio.getStreamMaxVolume(AudioManager.STREAM_MUSIC) * share).toInt()
        val now = audio.getStreamVolume(AudioManager.STREAM_MUSIC)
        if (now >= wanted) return
        if (usualVolume == null) usualVolume = now
        setVolume(wanted)
    }

    override fun beNormal() {
        usualVolume?.let(::setVolume)
        usualVolume = null
    }

    private fun setVolume(volume: Int) =
        try {
            audio.setStreamVolume(AudioManager.STREAM_MUSIC, volume, 0)
        } catch (_: SecurityException) {
        }

    override fun release() {
        canSpeak = false
        isReady = false
        speech?.shutdown()
        speech = null
        beeper?.release()
        beeper = null
        audio.abandonAudioFocusRequest(quietOthers)
    }

    private fun choose(language: String) {
        val engine = speech ?: return
        val answer = engine.setLanguage(Locale.forLanguageTag(language))
        engine.setAudioAttributes(sound)
        engine.setOnUtteranceProgressListener(progress)
        engine.voices
            .orEmpty()
            .filter {
                it.locale.language == language && !it.isNetworkConnectionRequired &&
                    TextToSpeech.Engine.KEY_FEATURE_NOT_INSTALLED !in it.features
            }.minByOrNull { it.latency }
            ?.let { engine.voice = it }
        canSpeak = answer >= TextToSpeech.LANG_AVAILABLE
    }

    private fun createPlayer(tune: Tune): AudioTrack {
        val format =
            AudioFormat
                .Builder()
                .setSampleRate(Tune.RATE)
                .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                .setChannelMask(AudioFormat.CHANNEL_OUT_MONO)
                .build()
        return AudioTrack
            .Builder()
            .setAudioAttributes(sound)
            .setAudioFormat(format)
            .setBufferSizeInBytes(tune.bytes.size)
            .setTransferMode(AudioTrack.MODE_STATIC)
            .build()
            .apply { write(tune.bytes, 0, tune.bytes.size) }
    }

    private fun settle(
        id: String,
        isStarted: Boolean,
    ) {
        handler.post { started[id]?.complete(isStarted) }
    }

    private fun finish(id: String) {
        settle(id, false)
        handler.post { if (id == count.toString()) audio.abandonAudioFocusRequest(quietOthers) }
    }

    private companion object {
        const val MILLISECONDS = 1000L
        const val FOREVER = -1
    }
}
