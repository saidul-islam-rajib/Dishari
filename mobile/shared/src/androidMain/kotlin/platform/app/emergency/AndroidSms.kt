package platform.app.emergency

import android.Manifest
import android.app.Activity
import android.app.PendingIntent
import android.content.ActivityNotFoundException
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.telephony.SmsManager
import androidx.activity.ComponentActivity
import androidx.activity.result.ActivityResultLauncher
import androidx.activity.result.contract.ActivityResultContracts
import androidx.core.content.ContextCompat
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.withTimeoutOrNull
import java.util.UUID
import kotlin.time.Duration.Companion.minutes

class AndroidSms(
    private val context: Context,
) : PhoneSms {
    private var launcher: ActivityResultLauncher<String>? = null
    private var wasRefused = false
    private val current = MutableStateFlow(read())

    override val right: StateFlow<SmsRight> = current.asStateFlow()

    fun attach(activity: ComponentActivity) {
        launcher =
            activity.registerForActivityResult(ActivityResultContracts.RequestPermission()) { isGiven ->
                wasRefused = !isGiven && !activity.shouldShowRequestPermissionRationale(Manifest.permission.SEND_SMS)
                current.value = read()
            }
        current.value = read()
    }

    override fun ask() {
        launcher?.launch(Manifest.permission.SEND_SMS)
    }

    override suspend fun send(
        number: String,
        text: String,
    ): Boolean {
        if (read() != SmsRight.Given) return false
        val manager = findManager() ?: return false
        val results = Channel<Boolean>(Channel.UNLIMITED)
        val action = "${context.packageName}.sms.${UUID.randomUUID()}"
        val receiver =
            object : BroadcastReceiver() {
                override fun onReceive(
                    context: Context,
                    intent: Intent,
                ) {
                    results.trySend(resultCode == Activity.RESULT_OK)
                }
            }
        ContextCompat.registerReceiver(context, receiver, IntentFilter(action), ContextCompat.RECEIVER_NOT_EXPORTED)

        return try {
            val parts = manager.divideMessage(text)
            val sent =
                parts.indices.map { index ->
                    PendingIntent.getBroadcast(
                        context,
                        index,
                        Intent(action).setPackage(context.packageName),
                        PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_ONE_SHOT,
                    )
                }
            manager.sendMultipartTextMessage(number, null, parts, ArrayList(sent), null)
            withTimeoutOrNull(LONGEST_WAIT) { parts.all { results.receive() } } ?: false
        } catch (_: SecurityException) {
            false
        } catch (_: UnsupportedOperationException) {
            false
        } finally {
            context.unregisterReceiver(receiver)
        }
    }

    override suspend fun open(
        numbers: List<String>,
        text: String,
    ): ReadyMessage =
        try {
            context.startActivity(
                Intent(Intent.ACTION_SENDTO, Uri.fromParts("smsto", numbers.joinToString(";"), null))
                    .putExtra("sms_body", text)
                    .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
            )
            ReadyMessage.Unknown
        } catch (_: ActivityNotFoundException) {
            ReadyMessage.NotSent
        }

    @Suppress("DEPRECATION")
    private fun findManager(): SmsManager? =
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            context.getSystemService(SmsManager::class.java)
        } else {
            SmsManager.getDefault()
        }

    private fun read(): SmsRight =
        when {
            !isDeclared() -> SmsRight.NotPossible
            context.checkSelfPermission(PERMISSION) == PackageManager.PERMISSION_GRANTED -> SmsRight.Given
            wasRefused -> SmsRight.Refused
            else -> SmsRight.NotAsked
        }

    private fun isDeclared(): Boolean =
        context.packageManager.hasSystemFeature(FEATURE) &&
            context.packageManager
                .getPackageInfo(context.packageName, PackageManager.GET_PERMISSIONS)
                .requestedPermissions
                .orEmpty()
                .contains(PERMISSION)

    private companion object {
        const val PERMISSION = Manifest.permission.SEND_SMS
        val FEATURE =
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                PackageManager.FEATURE_TELEPHONY_MESSAGING
            } else {
                PackageManager.FEATURE_TELEPHONY
            }
        val LONGEST_WAIT = 1.minutes
    }
}
