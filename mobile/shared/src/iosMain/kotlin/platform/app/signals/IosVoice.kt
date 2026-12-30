package platform.app.signals

import kotlinx.cinterop.BetaInteropApi
import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.ObjCSignatureOverride
import kotlinx.cinterop.addressOf
import kotlinx.cinterop.usePinned
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.withTimeoutOrNull
import platform.AVFAudio.AVAudioPlayer
import platform.AVFAudio.AVAudioPlayerDelegateProtocol
import platform.AVFAudio.AVAudioSession
import platform.AVFAudio.AVAudioSessionCategoryOptionDuckOthers
import platform.AVFAudio.AVAudioSessionCategoryOptionInterruptSpokenAudioAndMixWithOthers
import platform.AVFAudio.AVAudioSessionCategoryPlayback
import platform.AVFAudio.AVAudioSessionModeVoicePrompt
import platform.AVFAudio.AVAudioSessionSetActiveOptionNotifyOthersOnDeactivation
import platform.AVFAudio.AVSpeechBoundary
import platform.AVFAudio.AVSpeechSynthesisVoice
import platform.AVFAudio.AVSpeechSynthesizer
import platform.AVFAudio.AVSpeechSynthesizerDelegateProtocol
import platform.AVFAudio.AVSpeechUtterance
import platform.AVFAudio.outputVolume
import platform.AVFAudio.setActive
import platform.Foundation.NSData
import platform.Foundation.create
import platform.darwin.NSObject
import kotlin.time.Duration

@OptIn(ExperimentalForeignApi::class)
class IosVoice : Voice {
    private val session = AVAudioSession.sharedInstance()
    private var speech: AVSpeechSynthesizer? = null
    private var beeper: AVAudioPlayer? = null
    private var siren: AVAudioPlayer? = null
    private var chosen: AVSpeechSynthesisVoice? = null
    private var current: AVSpeechUtterance? = null
    private var hasStarted: CompletableDeferred<Boolean>? = null

    override val canSpeak: Boolean get() = chosen != null

    override val isReady: Boolean get() = speech != null

    private val isSilent: Boolean get() = session.outputVolume == 0f

    private val speechWatcher =
        object : NSObject(), AVSpeechSynthesizerDelegateProtocol {
            @ObjCSignatureOverride
            override fun speechSynthesizer(
                synthesizer: AVSpeechSynthesizer,
                didStartSpeechUtterance: AVSpeechUtterance,
            ) {
                if (didStartSpeechUtterance == current) hasStarted?.complete(true)
            }

            @ObjCSignatureOverride
            override fun speechSynthesizer(
                synthesizer: AVSpeechSynthesizer,
                didFinishSpeechUtterance: AVSpeechUtterance,
            ) = finish(didFinishSpeechUtterance)

            @ObjCSignatureOverride
            override fun speechSynthesizer(
                synthesizer: AVSpeechSynthesizer,
                didCancelSpeechUtterance: AVSpeechUtterance,
            ) = finish(didCancelSpeechUtterance)
        }

    private val beepWatcher =
        object : NSObject(), AVAudioPlayerDelegateProtocol {
            override fun audioPlayerDidFinishPlaying(
                player: AVAudioPlayer,
                successfully: Boolean,
            ) {
                if (current == null) letOthersPlay()
            }
        }

    override fun prepare(language: String) {
        release()
        playOverOthers()
        chosen =
            AVSpeechSynthesisVoice
                .speechVoices()
                .filterIsInstance<AVSpeechSynthesisVoice>()
                .filter { it.language.substringBefore('-') == language }
                .maxByOrNull { it.quality }
        speech = AVSpeechSynthesizer().apply { delegate = speechWatcher }
        beeper =
            AVAudioPlayer(Beep.wave.toData(), null).apply {
                delegate = beepWatcher
                prepareToPlay()
            }
    }

    override suspend fun say(
        text: String,
        within: Duration,
    ): Boolean {
        val engine = speech ?: return false
        if (isSilent || !session.setActive(true, null)) return false

        val started = CompletableDeferred<Boolean>()
        val utterance = AVSpeechUtterance(string = text).also { it.voice = chosen }
        current = utterance
        hasStarted = started
        engine.stopSpeakingAtBoundary(AVSpeechBoundary.AVSpeechBoundaryImmediate)
        engine.speakUtterance(utterance)
        val isSaid = withTimeoutOrNull(within) { started.await() } == true

        if (!isSaid && current == utterance) {
            current = null
            engine.stopSpeakingAtBoundary(AVSpeechBoundary.AVSpeechBoundaryImmediate)
            letOthersPlay()
        }
        return isSaid
    }

    override fun beep(): Boolean {
        val player = beeper ?: return false
        if (isSilent || !session.setActive(true, null)) return false
        player.currentTime = 0.0
        return player.play()
    }

    override fun startSiren(): Boolean {
        stopSiren()
        playOverOthers()
        if (!session.setActive(true, null)) return false
        val player = AVAudioPlayer(SirenTune.wave.toData(), null).apply { numberOfLoops = FOREVER }
        siren = player
        return player.play()
    }

    override fun stopSiren() {
        if (siren == null) return
        siren?.stop()
        siren = null
        letOthersPlay()
    }

    private fun playOverOthers() {
        session.setCategory(
            AVAudioSessionCategoryPlayback,
            AVAudioSessionModeVoicePrompt,
            AVAudioSessionCategoryOptionDuckOthers or
                AVAudioSessionCategoryOptionInterruptSpokenAudioAndMixWithOthers,
            null,
        )
    }

    override fun release() {
        if (speech == null) return
        current = null
        chosen = null
        speech?.stopSpeakingAtBoundary(AVSpeechBoundary.AVSpeechBoundaryImmediate)
        speech = null
        beeper?.stop()
        beeper = null
        letOthersPlay()
    }

    private fun finish(utterance: AVSpeechUtterance) {
        if (utterance != current) return
        hasStarted?.complete(false)
        current = null
        letOthersPlay()
    }

    private fun letOthersPlay() {
        if (siren != null) return
        session.setActive(false, AVAudioSessionSetActiveOptionNotifyOthersOnDeactivation, null)
    }

    private companion object {
        const val FOREVER = -1L
    }
}

@OptIn(ExperimentalForeignApi::class, BetaInteropApi::class)
internal fun ByteArray.toData(): NSData = usePinned { NSData.create(bytes = it.addressOf(0), length = size.toULong()) }
