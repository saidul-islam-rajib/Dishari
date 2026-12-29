package platform.app.collecting

import android.Manifest
import android.annotation.SuppressLint
import android.content.Context
import android.content.pm.PackageManager
import android.util.Range
import androidx.activity.ComponentActivity
import androidx.activity.result.ActivityResultLauncher
import androidx.activity.result.contract.ActivityResultContracts
import androidx.camera.core.CameraSelector
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.video.FallbackStrategy
import androidx.camera.video.FileOutputOptions
import androidx.camera.video.Quality
import androidx.camera.video.QualitySelector
import androidx.camera.video.Recorder
import androidx.camera.video.Recording
import androidx.camera.video.VideoCapture
import androidx.camera.video.VideoRecordEvent
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.LifecycleRegistry
import kotlinx.coroutines.CompletableDeferred
import kotlinx.io.files.Path
import java.io.File
import java.util.concurrent.ExecutionException

class AndroidFilmCamera(
    private val context: Context,
    openRoll: suspend (FilmPlan) -> FilmRoll? = CameraRolls(context)::open,
) : FilmCamera {
    private val rolls = RollCamera(openRoll)
    private var launcher: ActivityResultLauncher<String>? = null
    private var answer = CompletableDeferred<Boolean>()

    override val isPossible: Boolean
        get() = context.packageManager.hasSystemFeature(PackageManager.FEATURE_CAMERA)

    fun attach(activity: ComponentActivity) {
        launcher =
            activity.registerForActivityResult(ActivityResultContracts.RequestPermission()) { answer.complete(it) }
    }

    override suspend fun askRight(): Boolean {
        if (isAllowed()) return true
        val ready = launcher ?: return false
        val next = CompletableDeferred<Boolean>()
        answer = next
        ready.launch(Manifest.permission.CAMERA)
        return next.await()
    }

    override suspend fun film(
        path: Path,
        plan: FilmPlan,
        onStart: () -> Unit,
    ) = rolls.film(path, plan, onStart)

    override suspend fun close() = rolls.close()

    private fun isAllowed() =
        context.checkSelfPermission(Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED
}

private class CameraRolls(
    private val context: Context,
) {
    suspend fun open(plan: FilmPlan): FilmRoll? {
        val ready = CompletableDeferred<Unit>()
        val coming = ProcessCameraProvider.getInstance(context)
        coming.addListener({ ready.complete(Unit) }, context.mainExecutor)
        ready.await()
        return try {
            CameraRoll(context, coming.get(), plan)
        } catch (_: ExecutionException) {
            null
        } catch (_: SecurityException) {
            null
        }
    }
}

private class CameraRoll(
    private val context: Context,
    private val cameras: ProcessCameraProvider,
    plan: FilmPlan,
) : FilmRoll,
    LifecycleOwner {
    private val life = LifecycleRegistry(this)
    private val recorder =
        Recorder
            .Builder()
            .setQualitySelector(chooseQuality(plan.lines))
            .setTargetVideoEncodingBitRate(plan.bitsPerSecond)
            .build()

    private var recording: Recording? = null

    override val lifecycle: Lifecycle get() = life

    init {
        life.currentState = Lifecycle.State.RESUMED
        val capture = VideoCapture.Builder(recorder).setTargetFrameRate(Range(LEAST_FRAMES, plan.frames)).build()
        val camera = cameras.bindToLifecycle(this, CameraSelector.DEFAULT_BACK_CAMERA, capture)
        val exposure = camera.cameraInfo.exposureState

        if (exposure.isExposureCompensationSupported) {
            val steps = -DARKER_STOPS / exposure.exposureCompensationStep.toDouble()
            camera.cameraControl.setExposureCompensationIndex(
                steps.toInt().coerceIn(exposure.exposureCompensationRange.lower, 0),
            )
        }
    }

    @SuppressLint("MissingPermission")
    override fun start(
        path: Path,
        plan: FilmPlan,
        onStart: () -> Unit,
        onEnd: (FilmEnd) -> Unit,
    ) {
        val options =
            FileOutputOptions
                .Builder(File(path.toString()))
                .setDurationLimitMillis(plan.longest.inWholeMilliseconds)
                .build()
        recording =
            recorder.prepareRecording(context, options).start(context.mainExecutor) { event ->
                when (event) {
                    is VideoRecordEvent.Start -> onStart()
                    is VideoRecordEvent.Finalize -> onEnd(readEnd(event.error))
                }
            }
    }

    override fun stop() {
        recording?.stop()
        recording = null
    }

    override fun close() {
        life.currentState = Lifecycle.State.DESTROYED
        cameras.unbindAll()
    }

    private companion object {
        const val LEAST_FRAMES = 24
        const val DARKER_STOPS = 1.0
    }
}

internal fun readEnd(error: Int): FilmEnd =
    when (error) {
        VideoRecordEvent.Finalize.ERROR_NONE, VideoRecordEvent.Finalize.ERROR_DURATION_LIMIT_REACHED -> FilmEnd.Complete
        else -> FilmEnd.Interrupted
    }

internal fun chooseQuality(lines: Int): QualitySelector {
    val quality =
        when {
            lines > FULL_LINES -> Quality.UHD
            lines > SMALL_LINES -> Quality.FHD
            else -> Quality.HD
        }
    return QualitySelector.from(quality, FallbackStrategy.lowerQualityOrHigherThan(quality))
}

private const val FULL_LINES = 1080
private const val SMALL_LINES = 720
