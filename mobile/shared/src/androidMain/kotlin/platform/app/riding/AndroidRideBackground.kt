package platform.app.riding

import android.Manifest
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.result.ActivityResultLauncher
import androidx.activity.result.contract.ActivityResultContracts
import com.google.android.gms.common.ConnectionResult
import com.google.android.gms.common.GoogleApiAvailability
import com.google.android.gms.location.ActivityRecognition
import com.google.android.gms.location.ActivityTransition
import com.google.android.gms.location.ActivityTransitionRequest
import com.google.android.gms.location.ActivityTransitionResult
import com.google.android.gms.location.DetectedActivity
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

class AndroidRideBackground(
    private val context: Context,
    private val service: Class<*>,
    private val starter: Class<out BroadcastReceiver>,
    private val hasRecognition: () -> Boolean = { hasGoogleServices(context) },
    private val watchRides: (PendingIntent) -> Unit = { watchVehicles(context, it) },
) : RideBackground {
    private var noticeLauncher: ActivityResultLauncher<String>? = null
    private var launcher: ActivityResultLauncher<Array<String>>? = null
    private val current = MutableStateFlow(read())

    override val selfStart: StateFlow<SelfStart> = current.asStateFlow()

    fun attach(activity: ComponentActivity) {
        noticeLauncher = activity.registerForActivityResult(ActivityResultContracts.RequestPermission()) { refresh() }
        launcher =
            activity.registerForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { answers ->
                refresh()
                if (answers.isNotEmpty() && answers.values.all { it }) askNext() else openPhoneSettings()
            }
    }

    override fun refresh() {
        current.value = read()
        if (current.value == SelfStart.On) watchRides(createSignal())
    }

    override fun askSelfStart() = askNext()

    fun askForNotices() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU && !isGiven(Manifest.permission.POST_NOTIFICATIONS)) {
            noticeLauncher?.launch(Manifest.permission.POST_NOTIFICATIONS)
        }
    }

    override fun keepReady() {
        try {
            context.startForegroundService(Intent(context, service))
        } catch (_: IllegalStateException) {
            return
        }
    }

    override fun rest() {
        context.stopService(Intent(context, service))
    }

    private fun askNext() {
        steps().firstOrNull { !isGiven(it) }?.let { launcher?.launch(arrayOf(it)) }
    }

    private fun read(): SelfStart =
        when {
            !hasRecognition() -> SelfStart.NotPossible
            steps().minus(OPTIONAL).all(::isGiven) -> SelfStart.On
            else -> SelfStart.NotAllowed
        }

    private fun steps(): List<String> =
        buildList {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) add(Manifest.permission.POST_NOTIFICATIONS)
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                add(Manifest.permission.ACTIVITY_RECOGNITION)
                add(Manifest.permission.ACCESS_BACKGROUND_LOCATION)
            }
        }

    private fun isGiven(permission: String): Boolean =
        context.checkSelfPermission(permission) == PackageManager.PERMISSION_GRANTED

    private fun openPhoneSettings() =
        context.startActivity(
            Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", context.packageName, null))
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
        )

    private fun createSignal(): PendingIntent =
        PendingIntent.getBroadcast(
            context,
            0,
            Intent(context, starter).setAction(RIDE_NOTICED),
            PendingIntent.FLAG_UPDATE_CURRENT or
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) PendingIntent.FLAG_MUTABLE else 0,
        )

    companion object {
        const val RIDE_NOTICED = "platform.app.RIDE_NOTICED"
        private const val OPTIONAL = "android.permission.POST_NOTIFICATIONS"
        private val VEHICLES = listOf(DetectedActivity.IN_VEHICLE, DetectedActivity.ON_BICYCLE)

        fun isRideStart(intent: Intent): Boolean =
            ActivityTransitionResult.extractResult(intent)?.transitionEvents.orEmpty().any {
                it.activityType in VEHICLES && it.transitionType == ActivityTransition.ACTIVITY_TRANSITION_ENTER
            }

        private fun hasGoogleServices(context: Context) =
            GoogleApiAvailability.getInstance().isGooglePlayServicesAvailable(context) == ConnectionResult.SUCCESS

        private fun watchVehicles(
            context: Context,
            signal: PendingIntent,
        ) {
            val starts =
                VEHICLES.map {
                    ActivityTransition
                        .Builder()
                        .setActivityType(it)
                        .setActivityTransition(ActivityTransition.ACTIVITY_TRANSITION_ENTER)
                        .build()
                }

            try {
                ActivityRecognition
                    .getClient(
                        context,
                    ).requestActivityTransitionUpdates(ActivityTransitionRequest(starts), signal)
            } catch (_: SecurityException) {
                return
            }
        }
    }
}
