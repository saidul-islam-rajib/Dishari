package platform.app.reporting

import kotlinx.cinterop.ExperimentalForeignApi
import platform.BackgroundTasks.BGProcessingTaskRequest
import platform.BackgroundTasks.BGTaskScheduler
import platform.Foundation.NSBundle
import platform.darwin.dispatch_get_main_queue

class IosLaterSending(
    private val run: SendRun,
) : LaterSending {
    private val name = NSBundle.mainBundle.bundleIdentifier?.let { "$it.reports" }
    private val scheduler = BGTaskScheduler.sharedScheduler
    private val isAllowed =
        (NSBundle.mainBundle.objectForInfoDictionaryKey(ALLOWED) as? List<*>).orEmpty().contains(name)

    fun prepare() {
        if (!isAllowed) return

        scheduler.registerForTaskWithIdentifier(name!!, dispatch_get_main_queue()) { task ->
            task?.expirationHandler = {
                run.stop()
                ask(onFreeNetworkOnly = false)
                task.setTaskCompletedWithSuccess(false)
            }
            run.start { isAllSent ->
                if (!isAllSent) ask(onFreeNetworkOnly = false)
                task?.setTaskCompletedWithSuccess(true)
            }
        }
    }

    @OptIn(ExperimentalForeignApi::class)
    override fun ask(onFreeNetworkOnly: Boolean) {
        if (!isAllowed) return
        val request = BGProcessingTaskRequest(name!!)
        request.requiresNetworkConnectivity = true
        scheduler.submitTaskRequest(request, null)
    }

    override fun rest() {
        if (isAllowed) scheduler.cancelTaskRequestWithIdentifier(name!!)
    }

    private companion object {
        const val ALLOWED = "BGTaskSchedulerPermittedIdentifiers"
    }
}
