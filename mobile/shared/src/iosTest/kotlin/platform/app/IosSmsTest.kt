package platform.app

import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.runBlocking
import platform.MessageUI.MFMessageComposeViewController
import platform.MessageUI.MessageComposeResult
import platform.app.emergency.IosSms
import platform.app.emergency.ReadyMessage
import platform.app.emergency.SmsRight
import platform.app.emergency.SmsWatcher
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse

@OptIn(ExperimentalCoroutinesApi::class)
class IosSmsTest {
    @Test
    fun an_iphone_never_sends_by_itself() =
        runBlocking {
            val sms = IosSms(canWrite = { false }, findScreen = { null })
            assertEquals(SmsRight.NotPossible, sms.right.value)
            assertFalse(sms.send("+8801800000000", "text"))
        }

    @Test
    fun only_a_sent_message_counts() {
        val results =
            listOf(
                MessageComposeResult.MessageComposeResultSent,
                MessageComposeResult.MessageComposeResultCancelled,
                MessageComposeResult.MessageComposeResultFailed,
            ).map { result ->
                val watcher = SmsWatcher()
                watcher.messageComposeViewController(MFMessageComposeViewController(), result)
                watcher.result.getCompleted()
            }
        assertEquals(listOf(ReadyMessage.Sent, ReadyMessage.NotSent, ReadyMessage.NotSent), results)
    }
}
