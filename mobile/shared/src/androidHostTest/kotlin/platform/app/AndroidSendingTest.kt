package platform.app

import android.app.job.JobInfo
import android.app.job.JobParameters
import android.app.job.JobScheduler
import android.app.job.JobService
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import org.robolectric.shadows.ShadowNetworkCapabilities
import platform.app.connection.AndroidNetworkWatch
import platform.app.connection.Network
import platform.app.reporting.AndroidLaterSending
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.test.assertSame
import kotlin.test.assertTrue

class QuietService : JobService() {
    override fun onStartJob(params: JobParameters) = false

    override fun onStopJob(params: JobParameters) = false
}

@RunWith(RobolectricTestRunner::class)
@Suppress("DEPRECATION")
class AndroidSendingTest {
    private val app = RuntimeEnvironment.getApplication()
    private val scheduler = app.getSystemService(JobScheduler::class.java)
    private val connection = app.getSystemService(ConnectivityManager::class.java)

    private fun networkWith(vararg capabilities: Int) =
        ShadowNetworkCapabilities.newInstance().also { all ->
            capabilities.forEach { shadowOf(all).addCapability(it) }
        }

    @Test
    fun `sending waits for the right network and survives a restart`() {
        val later = AndroidLaterSending(app, QuietService::class.java)
        later.ask(onFreeNetworkOnly = false)
        val first = scheduler.allPendingJobs.single()
        assertTrue(first.isPersisted)
        assertEquals(JobInfo.NETWORK_TYPE_ANY, first.networkType)

        later.ask(onFreeNetworkOnly = false)
        assertSame(first, scheduler.allPendingJobs.single())
        later.ask(onFreeNetworkOnly = true)
        assertEquals(JobInfo.NETWORK_TYPE_UNMETERED, scheduler.allPendingJobs.single().networkType)

        later.rest()
        assertTrue(scheduler.allPendingJobs.isEmpty())
    }

    @Test
    fun `the network is followed`() {
        val shadow = shadowOf(connection)
        val active = connection.activeNetwork
        shadow.setNetworkCapabilities(active, networkWith())
        val watch = AndroidNetworkWatch(app)
        assertEquals(Network.Paid, watch.state.value)

        val callback = shadow.networkCallbacks.single()
        callback.onCapabilitiesChanged(active!!, networkWith(NetworkCapabilities.NET_CAPABILITY_NOT_METERED))
        assertEquals(Network.Free, watch.state.value)
        callback.onLost(active)
        assertEquals(Network.None, watch.state.value)
        assertNull(connection.getNetworkCapabilities(null))
    }
}
