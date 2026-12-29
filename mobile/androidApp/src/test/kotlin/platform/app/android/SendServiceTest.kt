package platform.app.android

import android.app.job.JobParameters
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.util.ReflectionHelpers

@RunWith(RobolectricTestRunner::class)
class SendServiceTest {
    @Test
    fun `the phone starts it again when it had to stop`() {
        val service = Robolectric.buildService(SendService::class.java).create()
        val job = ReflectionHelpers.newInstance(JobParameters::class.java)

        assertTrue(service.get().onStartJob(job))
        assertTrue(service.get().onStopJob(job))
        shadowOf(service.get().mainLooper).idle()
        service.destroy()
    }
}
