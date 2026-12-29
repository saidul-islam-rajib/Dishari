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
import androidx.annotation.RequiresApi
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.launch
import platform.app.Device
import platform.app.Parts
import platform.app.chooseLanguage
import platform.app.texts.Texts
import platform.app.texts.readTexts
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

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
        val texts = device.files.readTexts(device.chooseLanguage(ready.languages.keys))
        parts = ready
        val helpers =
            scope.launch {
                launch { ready.work.run() }
                launch { ready.recorder.run() }
                launch { stayAwake() }
                launch { ready.signals.texts.collect { write(texts, it, ready) } }
                launch {
                    combine(ready.rides.now, ready.recorder.isWanted) { ride, isFilming ->
                        (ride?.moment?.state?.text ?: "app.ride_waiting") to isFilming
                    }.distinctUntilChanged()
                        .collect { (text, isFilming) -> show(texts, text, isFilming) }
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

    private fun show(
        texts: Texts?,
        key: String?,
        isFilming: Boolean = false,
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
                startForeground(NOTICE, notice.build(), chooseKinds(isFilming))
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

    @RequiresApi(Build.VERSION_CODES.Q)
    private fun chooseKinds(isFilming: Boolean): Int =
        if (isFilming && Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            ServiceInfo.FOREGROUND_SERVICE_TYPE_LOCATION or ServiceInfo.FOREGROUND_SERVICE_TYPE_CAMERA
        } else {
            ServiceInfo.FOREGROUND_SERVICE_TYPE_LOCATION
        }

    private fun write(
        texts: Texts,
        warning: String,
        parts: Parts,
    ) {
        val manager = getSystemService(NotificationManager::class.java)
        val channel =
            NotificationChannel(WARNINGS, texts.write("app.warning_channel"), NotificationManager.IMPORTANCE_HIGH)
        channel.setSound(null, null)
        channel.enableVibration(false)
        channel.lockscreenVisibility = Notification.VISIBILITY_PUBLIC
        manager.createNotificationChannel(channel)
        val seconds =
            parts.settings.values.value
                .wholeNumber("signal.text_seconds")
        manager.notify(
            WARNING,
            Notification
                .Builder(this, WARNINGS)
                .setSmallIcon(R.drawable.ride_icon)
                .setContentTitle(warning)
                .setCategory(Notification.CATEGORY_ALARM)
                .setVisibility(Notification.VISIBILITY_PUBLIC)
                .setTimeoutAfter(seconds.seconds.inWholeMilliseconds)
                .build(),
        )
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
        const val WARNINGS = "warnings"
        const val WARNING = 2
        private val AWAKE = 1.minutes
    }
}
