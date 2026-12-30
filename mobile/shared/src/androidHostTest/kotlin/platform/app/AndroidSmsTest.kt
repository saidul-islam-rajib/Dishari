package platform.app

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Looper
import android.telephony.SmsManager
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.runBlocking
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import platform.app.emergency.AndroidSms
import platform.app.emergency.ReadyMessage
import platform.app.emergency.SmsRight
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue

private const val NUMBER = "+8801800000000"

@Suppress("DEPRECATION")
@RunWith(RobolectricTestRunner::class)
class AndroidSmsTest {
    private val app = RuntimeEnvironment.getApplication()
    private val manager by lazy { shadowOf(SmsManager.getDefault()) }

    private fun allow() {
        listOf(PackageManager.FEATURE_TELEPHONY, PackageManager.FEATURE_TELEPHONY_MESSAGING).forEach {
            shadowOf(app.packageManager).setSystemFeature(it, true)
        }
        shadowOf(app.packageManager)
            .getInternalMutablePackageInfo(app.packageName)
            .requestedPermissions = arrayOf(Manifest.permission.SEND_SMS)
        shadowOf(app).grantPermissions(
            Manifest.permission.SEND_SMS,
            "${app.packageName}.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION",
        )
    }

    private fun send(vararg results: Int): Boolean {
        val sms = AndroidSms(app)
        val answer = CoroutineScope(Dispatchers.Main.immediate).async { sms.send(NUMBER, "text") }
        manager.lastSentMultipartTextMessageParams.sentIntents.zip(results.toList()).forEach { (intent, result) ->
            intent.send(result)
        }
        shadowOf(Looper.getMainLooper()).idle()
        return runBlocking { answer.await() }
    }

    @Test
    fun `an app without the permission only opens a ready message`() =
        runBlocking {
            val sms = AndroidSms(app)
            assertEquals(SmsRight.NotPossible, sms.right.value)
            assertFalse(sms.send(NUMBER, "text"))
            assertEquals(ReadyMessage.Unknown, sms.open(listOf(NUMBER, "+8801900000000"), "Call me"))

            val intent = shadowOf(app).nextStartedActivity
            assertEquals(Intent.ACTION_SENDTO, intent.action)
            assertEquals("$NUMBER;+8801900000000", intent.data?.schemeSpecificPart)
            assertEquals("Call me", intent.getStringExtra("sms_body"))
        }

    @Test
    fun `a phone without a sim card says that nothing was sent`() {
        allow()
        assertFalse(runBlocking { AndroidSms(app).send(NUMBER, "text") })
    }

    @Test
    @Config(sdk = [28])
    fun `a message counts as sent only when the network took it`() {
        allow()
        assertEquals(SmsRight.Given, AndroidSms(app).right.value)
        assertTrue(send(Activity.RESULT_OK))
        assertEquals(NUMBER, manager.lastSentMultipartTextMessageParams.destinationAddress)
        assertFalse(send(SmsManager.RESULT_ERROR_NO_SERVICE))
    }
}
