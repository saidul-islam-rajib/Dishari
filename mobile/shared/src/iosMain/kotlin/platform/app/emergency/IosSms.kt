package platform.app.emergency

import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.withContext
import platform.MessageUI.MFMessageComposeViewController
import platform.MessageUI.MFMessageComposeViewControllerDelegateProtocol
import platform.MessageUI.MessageComposeResult
import platform.UIKit.UIViewController
import platform.app.screen.findOpenScreen
import platform.darwin.NSObject

class IosSms(
    private val canWrite: () -> Boolean = MFMessageComposeViewController::canSendText,
    private val findScreen: () -> UIViewController? = ::findOpenScreen,
) : PhoneSms {
    private var watcher: SmsWatcher? = null

    override val right: StateFlow<SmsRight> = NoSms.right

    override fun ask() = Unit

    override suspend fun send(
        number: String,
        text: String,
    ): Boolean = false

    override suspend fun open(
        numbers: List<String>,
        text: String,
    ): ReadyMessage =
        withContext(Dispatchers.Main) {
            val screen = findScreen()?.takeIf { canWrite() } ?: return@withContext ReadyMessage.NotSent
            val next = SmsWatcher()
            watcher = next
            val writer = MFMessageComposeViewController()
            writer.recipients = numbers
            writer.body = text
            writer.messageComposeDelegate = next
            screen.presentViewController(writer, animated = true, completion = null)
            next.result.await().also { watcher = null }
        }
}

internal class SmsWatcher :
    NSObject(),
    MFMessageComposeViewControllerDelegateProtocol {
    val result = CompletableDeferred<ReadyMessage>()

    override fun messageComposeViewController(
        controller: MFMessageComposeViewController,
        didFinishWithResult: MessageComposeResult,
    ) {
        controller.dismissViewControllerAnimated(true, completion = null)
        finish(didFinishWithResult)
    }

    fun finish(ending: MessageComposeResult) {
        result.complete(
            if (ending == MessageComposeResult.MessageComposeResultSent) ReadyMessage.Sent else ReadyMessage.NotSent,
        )
    }
}
