package platform.app.reporting

import android.Manifest
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.provider.MediaStore
import androidx.activity.ComponentActivity
import androidx.activity.result.ActivityResultLauncher
import androidx.activity.result.contract.ActivityResultContracts
import androidx.core.content.FileProvider
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.io.files.Path
import java.io.File
import kotlin.time.Duration

class AndroidCamera(
    private val context: Context,
) : Camera {
    private class Launchers(
        val right: ActivityResultLauncher<String>,
        val shots: Map<ShotKind, ActivityResultLauncher<Uri>>,
    )

    private var launchers: Launchers? = null
    private var answer = CompletableDeferred<Boolean>()
    private var longest = Duration.ZERO

    override val kinds: Set<ShotKind>
        get() =
            if (context.packageManager.hasSystemFeature(PackageManager.FEATURE_CAMERA_ANY)) {
                ShotKind.entries.toSet()
            } else {
                emptySet()
            }

    fun attach(activity: ComponentActivity) {
        val clip =
            object : ActivityResultContracts.CaptureVideo() {
                override fun createIntent(
                    context: Context,
                    input: Uri,
                ): Intent =
                    super
                        .createIntent(context, input)
                        .putExtra(MediaStore.EXTRA_DURATION_LIMIT, longest.inWholeSeconds.toInt())
            }
        launchers =
            Launchers(
                activity.registerForActivityResult(ActivityResultContracts.RequestPermission(), ::finish),
                mapOf(
                    ShotKind.Picture to
                        activity.registerForActivityResult(ActivityResultContracts.TakePicture(), ::finish),
                    ShotKind.Video to activity.registerForActivityResult(clip, ::finish),
                ),
            )
    }

    override suspend fun take(
        kind: ShotKind,
        path: Path,
        longest: Duration,
    ): ShotResult {
        val ready = launchers ?: return ShotResult.NotPossible
        val isAllowed = isAllowed() || wait { ready.right.launch(Manifest.permission.CAMERA) }
        if (!isAllowed) return ShotResult.NotAllowed
        this.longest = longest
        val place = FileProvider.getUriForFile(context, "${context.packageName}.files", File(path.toString()))

        return try {
            if (wait { ready.shots.getValue(kind).launch(place) }) ShotResult.Taken else ShotResult.Cancelled
        } catch (_: ActivityNotFoundException) {
            ShotResult.NotPossible
        }
    }

    override suspend fun shrink(
        path: Path,
        longestPixels: Int,
    ) = withContext(Dispatchers.IO) { shrinkPicture(File(path.toString()), longestPixels) }

    private suspend fun wait(start: () -> Unit): Boolean {
        val next = CompletableDeferred<Boolean>()
        answer = next
        start()
        return next.await()
    }

    private fun finish(isDone: Boolean) {
        answer.complete(isDone)
    }

    private fun isAllowed() =
        context.checkSelfPermission(Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED
}
