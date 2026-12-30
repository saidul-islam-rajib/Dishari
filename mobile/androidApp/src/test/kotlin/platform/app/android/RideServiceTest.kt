package platform.app.android

import android.Manifest
import android.app.Notification
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.location.Location
import android.location.LocationManager
import android.os.Looper
import android.os.SystemClock
import com.google.android.gms.common.internal.safeparcel.SafeParcelableSerializer
import com.google.android.gms.location.ActivityTransition
import com.google.android.gms.location.ActivityTransitionEvent
import com.google.android.gms.location.ActivityTransitionResult
import com.google.android.gms.location.DetectedActivity
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.LOCATION
import platform.app.riding.AndroidRideBackground
import platform.app.riding.SelfStart
import platform.app.settings.Preferences
import platform.app.signals.SignalWay
import platform.app.signals.VibrationLevel
import java.time.Duration
import kotlin.time.Clock

@RunWith(RobolectricTestRunner::class)
class RideServiceTest {
    private val app = RuntimeEnvironment.getApplication() as PhoneApplication
    private val locations = app.getSystemService(LocationManager::class.java)
    private val looper = shadowOf(Looper.getMainLooper())

    private fun allow(vararg more: String) {
        shadowOf(app).grantPermissions(
            Manifest.permission.ACCESS_FINE_LOCATION,
            Manifest.permission.ACCESS_COARSE_LOCATION,
            *more,
        )
        app.device.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), true, "en")
        app.device.location.refresh()
    }

    private fun noticeText(service: RideService) =
        shadowOf(service).lastForegroundNotification.extras.getString("android.text")

    private fun waitFor(isDone: () -> Boolean) {
        repeat(WAITS) {
            looper.idle()
            if (isDone()) return
            Thread.sleep(PAUSE)
        }
        assertTrue(isDone())
    }

    private fun move(second: Int) {
        val next =
            Location(LocationManager.GPS_PROVIDER).apply {
                latitude = 23.8 + second * 0.0001
                longitude = 90.4
                accuracy = 4f
                speed = 11f
                bearing = 0f
                elapsedRealtimeNanos = SystemClock.elapsedRealtimeNanos()
            }
        shadowOf(locations).simulateLocation(next)
        looper.idleFor(Duration.ofSeconds(1))
    }

    private fun vehicle(transition: Int = ActivityTransition.ACTIVITY_TRANSITION_ENTER): Intent {
        val event = ActivityTransitionEvent(DetectedActivity.IN_VEHICLE, transition, 1)
        val intent = Intent(app, RideStarter::class.java).setAction(AndroidRideBackground.RIDE_NOTICED)
        SafeParcelableSerializer.serializeToIntentExtra(
            ActivityTransitionResult(listOf(event)),
            intent,
            "com.google.android.location.internal.EXTRA_ACTIVITY_TRANSITION_RESULT",
        )
        return intent
    }

    @Test
    fun `a locked phone keeps getting positions and the notice follows the ride`() {
        allow()
        val service = Robolectric.buildService(RideService::class.java).create().startCommand(0, 1)
        waitFor { noticeText(service.get()) == "Ready. Warnings start when you ride." }

        repeat(12, ::move)

        waitFor { noticeText(service.get()) == "No warnings available here" }
        assertFalse(shadowOf(service.get()).isStoppedBySelf)
        service.destroy()
        looper.idle()
        assertTrue(shadowOf(locations).getLocationRequests(LocationManager.GPS_PROVIDER).isEmpty())
    }

    @Test
    fun `the button in the notice ends the ride`() {
        allow()
        val service = Robolectric.buildService(RideService::class.java).create().startCommand(0, 1)
        waitFor { noticeText(service.get()) != null }
        repeat(12, ::move)
        waitFor { noticeText(service.get()) == "No warnings available here" }

        service.get().onStartCommand(Intent(RideService.END), 0, 2)

        assertTrue(shadowOf(service.get()).isStoppedBySelf)
        assertEquals(
            "End ride",
            shadowOf(service.get())
                .lastForegroundNotification.actions
                .single()
                .title,
        )
    }

    @Test
    fun `a locked phone may go on filming while a ride is recorded`() {
        allow(Manifest.permission.CAMERA)
        val service = Robolectric.buildService(RideService::class.java).create().startCommand(0, 1)
        waitFor { noticeText(service.get()) == "Ready. Warnings start when you ride." }
        val recorder = runBlocking { app.device.open() }.recorder
        assertEquals(ServiceInfo.FOREGROUND_SERVICE_TYPE_LOCATION, service.get().foregroundServiceType)

        assertTrue(runBlocking { recorder.start() })
        waitFor { service.get().foregroundServiceType and ServiceInfo.FOREGROUND_SERVICE_TYPE_CAMERA != 0 }

        recorder.stop()
        waitFor { service.get().foregroundServiceType == ServiceInfo.FOREGROUND_SERVICE_TYPE_LOCATION }
        service.destroy()
    }

    @Test
    fun `a written warning shows on the locked screen and leaves by itself`() {
        allow()
        app.device.preferences.change(Preferences(signals = setOf(SignalWay.Text)))
        Robolectric.buildService(RideService::class.java).create().startCommand(0, 1)
        val notices = shadowOf(app.getSystemService(NotificationManager::class.java))
        val signals = runBlocking { app.device.open() }.signals

        waitFor {
            CoroutineScope(Dispatchers.Unconfined).launch { signals.tell("Pothole ahead", VibrationLevel.Serious) }
            notices.getNotification(RideService.WARNING) != null
        }

        val notice = notices.getNotification(RideService.WARNING)
        assertEquals("Pothole ahead", notice.extras.getString("android.title"))
        assertEquals(Notification.VISIBILITY_PUBLIC, notice.visibility)
        assertEquals(8000L, notice.timeoutAfter)
    }

    @Test
    fun `after a crash the locked screen asks and its button answers`() {
        allow()
        app.device.storage.write("crash-question", "\"${Clock.System.now()}\"")
        val service = Robolectric.buildService(RideService::class.java).create().startCommand(0, 1)
        val notices = shadowOf(app.getSystemService(NotificationManager::class.java))
        waitFor { notices.getNotification(RideService.CRASH) != null }

        val notice = notices.getNotification(RideService.CRASH)
        assertEquals("Are you okay?", notice.extras.getString("android.title"))
        assertEquals(Notification.VISIBILITY_PUBLIC, notice.visibility)
        assertEquals("I'm okay", notice.actions.single().title)

        service.get().onStartCommand(shadowOf(notice.actions.single().actionIntent).savedIntent, 0, 2)
        waitFor { notices.getNotification(RideService.CRASH) == null }
        assertNull(app.device.storage.read("crash-question"))
        assertFalse(shadowOf(service.get()).isStoppedBySelf)
    }

    @Test
    fun `starting again while it waits keeps one watch`() {
        allow()
        val service = Robolectric.buildService(RideService::class.java).create().startCommand(0, 1)
        waitFor { noticeText(service.get()) != null }
        service.startCommand(0, 2)
        looper.idle()
        assertEquals(1, shadowOf(locations).getLocationRequests(LocationManager.GPS_PROVIDER).size)
        assertNull(service.get().onBind(null))
    }

    @Test
    fun `a noticed ride starts the service only when it began and the rider agreed`() {
        val starter = RideStarter()
        starter.onReceive(app, vehicle())
        assertNull(shadowOf(app).nextStartedService)

        allow()
        starter.onReceive(app, vehicle(ActivityTransition.ACTIVITY_TRANSITION_EXIT))
        starter.onReceive(app, Intent(AndroidRideBackground.RIDE_NOTICED))
        assertNull(shadowOf(app).nextStartedService)

        starter.onReceive(app, vehicle())
        assertEquals(RideService::class.java.name, shadowOf(app).nextStartedService.component?.className)
    }

    @Test
    fun `after a restart of the phone rides are watched again`() {
        var watched = 0
        val background =
            AndroidRideBackground(app, RideService::class.java, RideStarter::class.java, {
                true
            }, { signal: PendingIntent ->
                assertNotNull(signal)
                watched++
            })
        assertEquals(SelfStart.NotAllowed, background.selfStart.value)
        background.refresh()
        assertEquals(0, watched)

        allow(Manifest.permission.ACTIVITY_RECOGNITION, Manifest.permission.ACCESS_BACKGROUND_LOCATION)
        background.refresh()
        assertEquals(SelfStart.On, background.selfStart.value)
        assertEquals(1, watched)

        RideStarter().onReceive(app, Intent(Intent.ACTION_BOOT_COMPLETED))
        assertNull(shadowOf(app).nextStartedService)
    }

    @Test
    fun `a phone without Google services says that it cannot start by itself`() {
        val background = AndroidRideBackground(app, RideService::class.java, RideStarter::class.java, { false })
        assertEquals(SelfStart.NotPossible, background.selfStart.value)
    }

    @Config(sdk = [28])
    @Test
    fun `an older phone needs no more than the location`() {
        val background =
            AndroidRideBackground(app, RideService::class.java, RideStarter::class.java, { true }, {})
        assertEquals(SelfStart.On, background.selfStart.value)
        allow()
        val service = Robolectric.buildService(RideService::class.java).create().startCommand(0, 1)
        waitFor { noticeText(service.get()) != null }
        assertNotNull(
            (
                app.getSystemService(
                    Context.NOTIFICATION_SERVICE,
                ) as NotificationManager
            ).getNotificationChannel(RideService.CHANNEL),
        )
    }

    private companion object {
        const val WAITS = 200
        const val PAUSE = 20L
    }
}
