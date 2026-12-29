package platform.app.reporting

import android.app.job.JobInfo
import android.app.job.JobScheduler
import android.app.job.JobService
import android.content.ComponentName
import android.content.Context

class AndroidLaterSending(
    private val context: Context,
    private val service: Class<out JobService>,
) : LaterSending {
    private val scheduler = context.getSystemService(JobScheduler::class.java)

    override fun ask(onFreeNetworkOnly: Boolean) {
        val network = if (onFreeNetworkOnly) JobInfo.NETWORK_TYPE_UNMETERED else JobInfo.NETWORK_TYPE_ANY
        val next =
            JobInfo
                .Builder(JOB, ComponentName(context, service))
                .setRequiredNetworkType(network)
                .setPersisted(true)
                .build()

        if (scheduler.getPendingJob(JOB)?.requiredNetwork != next.requiredNetwork) {
            scheduler.schedule(next)
        }
    }

    override fun rest() = scheduler.cancel(JOB)

    private companion object {
        const val JOB = 1
    }
}
