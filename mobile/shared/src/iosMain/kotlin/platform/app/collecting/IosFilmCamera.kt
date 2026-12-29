package platform.app.collecting

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.useContents
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.IO
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.io.files.Path
import platform.AVFoundation.AVCaptureConnection
import platform.AVFoundation.AVCaptureDevice
import platform.AVFoundation.AVCaptureDeviceFormat
import platform.AVFoundation.AVCaptureDeviceInput
import platform.AVFoundation.AVCaptureFileOutput
import platform.AVFoundation.AVCaptureFileOutputRecordingDelegateProtocol
import platform.AVFoundation.AVCaptureMovieFileOutput
import platform.AVFoundation.AVCaptureSession
import platform.AVFoundation.AVErrorMaximumDurationReached
import platform.AVFoundation.AVFrameRateRange
import platform.AVFoundation.AVMediaTypeVideo
import platform.AVFoundation.AVVideoAverageBitRateKey
import platform.AVFoundation.AVVideoCodecKey
import platform.AVFoundation.AVVideoCodecTypeH264
import platform.AVFoundation.AVVideoCompressionPropertiesKey
import platform.AVFoundation.activeMaxExposureDuration
import platform.CoreMedia.CMTimeCompare
import platform.CoreMedia.CMTimeMake
import platform.CoreMedia.CMTimeMakeWithSeconds
import platform.CoreMedia.CMVideoFormatDescriptionGetDimensions
import platform.Foundation.NSError
import platform.Foundation.NSURL
import platform.UIKit.UIApplication
import platform.app.reporting.askForCamera
import platform.app.reporting.hasCamera
import platform.darwin.NSObject
import platform.darwin.dispatch_async
import platform.darwin.dispatch_get_main_queue
import kotlin.math.abs
import kotlin.time.DurationUnit

class IosFilmCamera(
    private val isThere: () -> Boolean = ::hasCamera,
    private val askForRight: suspend () -> Boolean = ::askForCamera,
    openRoll: suspend (FilmPlan) -> FilmRoll? = ::openPhoneCamera,
) : FilmCamera {
    private val rolls = RollCamera(openRoll)

    override val isPossible: Boolean get() = isThere()

    override val ending = "mov"

    override suspend fun askRight(): Boolean = askForRight()

    override suspend fun film(
        path: Path,
        plan: FilmPlan,
        onStart: () -> Unit,
    ) = rolls.film(path, plan, onStart)

    override suspend fun close() = rolls.close()
}

private suspend fun openPhoneCamera(plan: FilmPlan): FilmRoll? {
    val device = AVCaptureDevice.defaultDeviceWithMediaType(AVMediaTypeVideo) ?: return null
    return withContext(Dispatchers.IO) { createRoll(device, plan) }?.also { it.keepScreenOn(true) }
}

@OptIn(ExperimentalForeignApi::class)
private fun createRoll(
    device: AVCaptureDevice,
    plan: FilmPlan,
): PhoneRoll? {
    val input = AVCaptureDeviceInput.deviceInputWithDevice(device, null) ?: return null
    val session = AVCaptureSession()
    val output = AVCaptureMovieFileOutput()
    if (!session.canAddInput(input) || !session.canAddOutput(output)) return null
    session.automaticallyConfiguresApplicationAudioSession = false
    session.beginConfiguration()
    session.addInput(input)
    session.addOutput(output)
    device.prepare(plan)
    output.connectionWithMediaType(AVMediaTypeVideo)?.let { output.prepare(it, plan) }
    session.commitConfiguration()
    session.startRunning()
    return PhoneRoll(session, output)
}

@OptIn(ExperimentalForeignApi::class)
private fun AVCaptureDevice.prepare(plan: FilmPlan) {
    if (!lockForConfiguration(null)) return
    val sizes = formats.filterIsInstance<AVCaptureDeviceFormat>().map { it.size() }
    val best = chooseFormat(sizes, plan)

    if (best != null) {
        activeFormat = best.format
        val frame = CMTimeMake(1, minOf(plan.frames.toDouble(), best.frames).toInt())
        activeVideoMinFrameDuration = frame
        activeVideoMaxFrameDuration = frame
        val shutter = CMTimeMake(1, plan.shutterParts)
        val isPossible = CMTimeCompare(shutter, best.format.minExposureDuration) >= 0
        if (isPossible) activeMaxExposureDuration = shutter
    }

    unlockForConfiguration()
}

private fun AVCaptureMovieFileOutput.prepare(
    connection: AVCaptureConnection,
    plan: FilmPlan,
) {
    setOutputSettings(
        mapOf<Any?, Any?>(
            AVVideoCodecKey to AVVideoCodecTypeH264,
            AVVideoCompressionPropertiesKey to mapOf<Any?, Any?>(AVVideoAverageBitRateKey to plan.bitsPerSecond),
        ),
        connection,
    )
}

internal data class FormatSize<T>(
    val format: T,
    val lines: Int,
    val frames: Double,
)

internal fun <T> chooseFormat(
    sizes: List<FormatSize<T>>,
    plan: FilmPlan,
): FormatSize<T>? {
    val nearest = sizes.minOfOrNull { abs(it.lines - plan.lines) } ?: return null
    val fitting = sizes.filter { abs(it.lines - plan.lines) == nearest }
    return fitting.filter { it.frames >= plan.frames }.minByOrNull { it.frames } ?: fitting.maxByOrNull { it.frames }
}

@OptIn(ExperimentalForeignApi::class)
private fun AVCaptureDeviceFormat.size() =
    FormatSize(
        this,
        CMVideoFormatDescriptionGetDimensions(formatDescription).useContents { height },
        videoSupportedFrameRateRanges.filterIsInstance<AVFrameRateRange>().maxOfOrNull { it.maxFrameRate } ?: 0.0,
    )

private class PhoneRoll(
    private val session: AVCaptureSession,
    private val output: AVCaptureMovieFileOutput,
) : FilmRoll {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private var watcher: PieceWatcher? = null

    fun keepScreenOn(isOn: Boolean) {
        UIApplication.sharedApplication.idleTimerDisabled = isOn
    }

    @OptIn(ExperimentalForeignApi::class)
    override fun start(
        path: Path,
        plan: FilmPlan,
        onStart: () -> Unit,
        onEnd: (FilmEnd) -> Unit,
    ) {
        check(session.isRunning())
        val next = PieceWatcher(onStart, onEnd)
        watcher = next
        output.maxRecordedDuration =
            CMTimeMakeWithSeconds(plan.longest.toDouble(DurationUnit.SECONDS), TIME_PARTS)
        output.startRecordingToOutputFileURL(NSURL.fileURLWithPath(path.toString()), next)
    }

    override fun stop() {
        if (output.isRecording()) output.stopRecording()
    }

    override fun close() {
        keepScreenOn(false)
        scope.launch { session.stopRunning() }
    }

    private companion object {
        const val TIME_PARTS = 600
    }
}

private class PieceWatcher(
    private val onStart: () -> Unit,
    private val onEnd: (FilmEnd) -> Unit,
) : NSObject(),
    AVCaptureFileOutputRecordingDelegateProtocol {
    override fun captureOutput(
        output: AVCaptureFileOutput,
        didStartRecordingToOutputFileAtURL: NSURL,
        fromConnections: List<*>,
    ) = dispatch_async(dispatch_get_main_queue()) { onStart() }

    override fun captureOutput(
        output: AVCaptureFileOutput,
        didFinishRecordingToOutputFileAtURL: NSURL,
        fromConnections: List<*>,
        error: NSError?,
    ) = dispatch_async(dispatch_get_main_queue()) { onEnd(readEnd(error)) }
}

internal fun readEnd(error: NSError?): FilmEnd =
    if (error == null || error.code == AVErrorMaximumDurationReached) FilmEnd.Complete else FilmEnd.Interrupted
