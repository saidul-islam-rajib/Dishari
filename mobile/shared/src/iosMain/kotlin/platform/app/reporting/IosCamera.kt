package platform.app.reporting

import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.io.files.Path
import platform.AVFoundation.AVAuthorizationStatusAuthorized
import platform.AVFoundation.AVAuthorizationStatusNotDetermined
import platform.AVFoundation.AVCaptureDevice
import platform.AVFoundation.AVMediaTypeVideo
import platform.AVFoundation.authorizationStatusForMediaType
import platform.AVFoundation.requestAccessForMediaType
import platform.Foundation.writeToFile
import platform.UIKit.UIApplication
import platform.UIKit.UIImage
import platform.UIKit.UIImageJPEGRepresentation
import platform.UIKit.UIImagePickerController
import platform.UIKit.UIImagePickerControllerDelegateProtocol
import platform.UIKit.UIImagePickerControllerOriginalImage
import platform.UIKit.UIImagePickerControllerSourceType
import platform.UIKit.UINavigationControllerDelegateProtocol
import platform.UIKit.UIViewController
import platform.UIKit.UIWindow
import platform.UIKit.UIWindowScene
import platform.darwin.NSObject
import kotlin.time.Duration

private const val QUALITY = 0.9

class IosCamera(
    private val isThere: () -> Boolean = ::hasCamera,
    private val askRight: suspend () -> Boolean = ::askForCamera,
    private val findScreen: () -> UIViewController? = ::findOpenScreen,
) : Camera {
    private var watcher: PickerWatcher? = null

    override val kinds: Set<ShotKind> get() = if (isThere()) setOf(ShotKind.Picture) else emptySet()

    override suspend fun take(
        kind: ShotKind,
        path: Path,
        longest: Duration,
    ): ShotResult =
        withContext(Dispatchers.Main) {
            when {
                kind !in kinds -> ShotResult.NotPossible
                !askRight() -> ShotResult.NotAllowed
                else -> show(path)
            }
        }

    private suspend fun show(path: Path): ShotResult {
        val screen = findScreen() ?: return ShotResult.NotPossible
        val next = PickerWatcher(path)
        watcher = next
        val picker = UIImagePickerController()
        picker.sourceType = UIImagePickerControllerSourceType.UIImagePickerControllerSourceTypeCamera
        picker.delegate = next
        screen.presentViewController(picker, animated = true, completion = null)
        return next.result.await().also { watcher = null }
    }
}

private class PickerWatcher(
    private val path: Path,
) : NSObject(),
    UIImagePickerControllerDelegateProtocol,
    UINavigationControllerDelegateProtocol {
    val result = CompletableDeferred<ShotResult>()

    override fun imagePickerController(
        picker: UIImagePickerController,
        didFinishPickingMediaWithInfo: Map<Any?, *>,
    ) {
        val picture = didFinishPickingMediaWithInfo[UIImagePickerControllerOriginalImage] as? UIImage
        val isWritten =
            picture
                ?.let { UIImageJPEGRepresentation(it, QUALITY) }
                ?.writeToFile(path.toString(), atomically = true) ?: false
        close(picker, if (isWritten) ShotResult.Taken else ShotResult.NotPossible)
    }

    override fun imagePickerControllerDidCancel(picker: UIImagePickerController) = close(picker, ShotResult.Cancelled)

    private fun close(
        picker: UIImagePickerController,
        answer: ShotResult,
    ) {
        picker.dismissViewControllerAnimated(true, completion = null)
        result.complete(answer)
    }
}

internal fun hasCamera(): Boolean =
    UIImagePickerController.isSourceTypeAvailable(
        UIImagePickerControllerSourceType.UIImagePickerControllerSourceTypeCamera,
    )

internal suspend fun askForCamera(): Boolean =
    when (AVCaptureDevice.authorizationStatusForMediaType(AVMediaTypeVideo)) {
        AVAuthorizationStatusAuthorized -> {
            true
        }

        AVAuthorizationStatusNotDetermined -> {
            val answer = CompletableDeferred<Boolean>()
            AVCaptureDevice.requestAccessForMediaType(AVMediaTypeVideo) { answer.complete(it) }
            answer.await()
        }

        else -> {
            false
        }
    }

private fun findOpenScreen(): UIViewController? {
    val window =
        UIApplication.sharedApplication.connectedScenes
            .filterIsInstance<UIWindowScene>()
            .flatMap { it.windows.filterIsInstance<UIWindow>() }
            .firstOrNull { it.isKeyWindow() }
    return generateSequence(window?.rootViewController) { it.presentedViewController }.lastOrNull()
}
