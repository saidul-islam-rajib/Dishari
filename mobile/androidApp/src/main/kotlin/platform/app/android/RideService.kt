package platform.app.android

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder
import android.os.PowerManager
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch
import platform.app.Device
import platform.app.Parts
import platform.app.readTexts
import platform.app.riding.RideNow
import platform.app.texts.Texts
import kotlin.time.Duration.Companion.minutes

class RideService : Service() {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private val device: Device get() = (application as PhoneApplication).device
    private var work: Job? = null
    private var parts: Parts? = null

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(
        intent: Intent?,
        flags: Int,
        startId: Int,
    ): Int {
        if (intent?.action == END) {
            parts?.rides?.stop()
            stopSelf()
        } else if (!show(null, null)) {
            stopSelf()
        } else if (work?.isActive == true) {
            parts?.watch?.waitLonger()
        } else {
            work = scope.launch { watch() }
        }
        return START_STICKY
    }

    override fun onDestroy() {
        scope.cancel()
        super.onDestroy()
    }

    private suspend fun watch() {
        val ready = device.open()
        val texts = device.readTexts(resources.configuration.locales[0].language)
        parts = ready
        val helpers =
            scope.launch {
                launch { ready.work.run() }
                launch { stayAwake() }
                launch {
                    ready.rides.now
                        .map(::textFor)
                        .distinctUntilChanged()
                        .collect { show(texts, it) }
                }
            }
        ready.watch.run()
        helpers.cancel()
        stopSelf()
    }

    private suspend fun stayAwake() {
        val lock =
            getSystemService(
                PowerManager::class.java,
            ).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "$packageName:ride")
        lock.setReferenceCounted(false)

        try {
            while (true) {
                lock.acquire((AWAKE + AWAKE).inWholeMilliseconds)
                delay(AWAKE)
            }
        } finally {
            lock.release()
        }
    }

    private fun textFor(ride: RideNow?): String =
        when {
            ride == null -> "app.ride_waiting"
            ride.moment.isPaused -> "app.ride_paused"
            else -> "app.ride_on"
        }

    private fun show(
        texts: Texts?,
        key: String?,
    ): Boolean {
        val name = getString(R.string.app_name)
        getSystemService(NotificationManager::class.java).createNotificationChannel(
            NotificationChannel(CHANNEL, texts?.write("app.ride_channel") ?: name, NotificationManager.IMPORTANCE_LOW),
        )
        val notice =
            Notification
                .Builder(this, CHANNEL)
                .setSmallIcon(R.drawable.ride_icon)
                .setContentTitle(name)
                .setContentText(key?.let { texts?.write(it) })
                .setOngoing(true)
                .setCategory(Notification.CATEGORY_SERVICE)
                .setContentIntent(
                    PendingIntent.getActivity(
                        this,
                        0,
                        Intent(this, MainActivity::class.java),
                        PendingIntent.FLAG_IMMUTABLE,
                    ),
                )
        texts?.let { notice.addAction(createEnd(it)) }

        return try {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                startForeground(NOTICE, notice.build(), ServiceInfo.FOREGROUND_SERVICE_TYPE_LOCATION)
            } else {
                startForeground(NOTICE, notice.build())
            }
            true
        } catch (_: SecurityException) {
            false
        } catch (_: IllegalStateException) {
            false
        }
    }

    private fun createEnd(texts: Texts): Notification.Action =
        Notification.Action
            .Builder(
                null,
                texts.write("app.ride_end"),
                PendingIntent.getService(this, 1, Intent(this, javaClass).setAction(END), PendingIntent.FLAG_IMMUTABLE),
            ).build()

    companion object {
        const val END = "platform.app.END_RIDE"
        const val CHANNEL = "ride"
        const val NOTICE = 1
        private val AWAKE = 1.minutes
    }
}
