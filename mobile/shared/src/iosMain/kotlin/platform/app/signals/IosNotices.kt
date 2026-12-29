package platform.app.signals

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.collectLatest
import platform.UserNotifications.UNAuthorizationOptionAlert
import platform.UserNotifications.UNAuthorizationStatusAuthorized
import platform.UserNotifications.UNMutableNotificationContent
import platform.UserNotifications.UNNotificationRequest
import platform.UserNotifications.UNUserNotificationCenter
import platform.app.Parts
import kotlin.time.Duration.Companion.seconds

class IosNotices {
    var isAllowed = false
        private set

    fun ask() = findCenter().requestAuthorizationWithOptions(UNAuthorizationOptionAlert) { _, _ -> refresh() }

    fun refresh() =
        findCenter().getNotificationSettingsWithCompletionHandler {
            isAllowed = it?.authorizationStatus == UNAuthorizationStatusAuthorized
        }

    suspend fun write(parts: Parts) {
        parts.signals.texts.collectLatest { text ->
            val content = UNMutableNotificationContent().apply { setTitle(text) }
            findCenter().addNotificationRequest(
                UNNotificationRequest.requestWithIdentifier(WARNING, content, null),
                null,
            )
            delay(
                parts.settings.values.value
                    .wholeNumber("signal.text_seconds")
                    .seconds,
            )
            findCenter().removeDeliveredNotificationsWithIdentifiers(listOf(WARNING))
        }
    }

    private fun findCenter() = UNUserNotificationCenter.currentNotificationCenter()

    private companion object {
        const val WARNING = "warning"
    }
}
