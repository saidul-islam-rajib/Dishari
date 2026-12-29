package platform.app.android

import android.app.job.JobParameters
import android.app.job.JobService
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import platform.app.reporting.SendRun

class SendService : JobService() {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private val run = SendRun(scope) { (application as PhoneApplication).device.open() }

    override fun onStartJob(params: JobParameters): Boolean {
        run.start { isAllSent -> jobFinished(params, !isAllSent) }
        return true
    }

    override fun onStopJob(params: JobParameters): Boolean {
        run.stop()
        return true
    }

    override fun onDestroy() {
        scope.cancel()
        super.onDestroy()
    }
}
