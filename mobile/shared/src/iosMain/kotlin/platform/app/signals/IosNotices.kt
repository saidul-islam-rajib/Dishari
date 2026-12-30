package platform.app.signals

import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch
import platform.UserNotifications.UNAuthorizationOptionAlert
import platform.UserNotifications.UNAuthorizationStatusAuthorized
import platform.UserNotifications.UNMutableNotificationContent
import platform.UserNotifications.UNNotificationAction
import platform.UserNotifications.UNNotificationCategory
import platform.UserNotifications.UNNotificationRequest
import platform.UserNotifications.UNNotificationResponse
import platform.UserNotifications.UNUserNotificationCenter
import platform.UserNotifications.UNUserNotificationCenterDelegateProtocol
import platform.app.Parts
import platform.app.emergency.CrashStep
import platform.app.texts.Texts
import platform.darwin.NSObject
import kotlin.time.Duration.Companion.seconds

class IosNotices(
    private val findTexts: suspend () -> Texts,
) {
    var isAllowed = false
        private set

    fun ask() = findCenter().requestAuthorizationWithOptions(UNAuthorizationOptionAlert) { _, _ -> refresh() }

    fun refresh() =
        findCenter().getNotificationSettingsWithCompletionHandler {
            isAllowed = it?.authorizationStatus == UNAuthorizationStatusAuthorized
        }

    suspend fun write(parts: Parts) =
        coroutineScope {
            launch { writeWarnings(parts) }
            launch { askAfterCrash(parts) }
        }

    private suspend fun askAfterCrash(parts: Parts) {
        val answers = CrashAnswers(parts.crash::answer)
        findCenter().delegate = answers

        try {
            parts.crash.step
                .map { it is CrashStep.Asking }
                .distinctUntilChanged()
                .collect {
                    if (it) {
                        showQuestion()
                    } else {
                        findCenter().removeDeliveredNotificationsWithIdentifiers(
                            listOf(CRASH),
                        )
                    }
                }
        } finally {
            findCenter().delegate = null
            findCenter().removeDeliveredNotificationsWithIdentifiers(listOf(CRASH))
        }
    }

    private suspend fun showQuestion() {
        val texts = findTexts()
        val okay = UNNotificationAction.actionWithIdentifier(OKAY, texts.write("app.crash_okay"), 0u)
        findCenter().setNotificationCategories(
            setOf(
                UNNotificationCategory.categoryWithIdentifier(
                    CRASH,
                    listOf(okay),
                    emptyList<String>(),
                    0u,
                ),
            ),
        )
        val content =
            UNMutableNotificationContent().apply {
                setTitle(texts.write("app.crash_question"))
                setBody(texts.write("app.crash_notice"))
                setCategoryIdentifier(CRASH)
            }
        findCenter().addNotificationRequest(UNNotificationRequest.requestWithIdentifier(CRASH, content, null), null)
    }

    private suspend fun writeWarnings(parts: Parts) {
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
        const val CRASH = "crash"
    }
}

internal const val OKAY = "okay"

internal class CrashAnswers(
    private val onOkay: () -> Unit,
) : NSObject(),
    UNUserNotificationCenterDelegateProtocol {
    override fun userNotificationCenter(
        center: UNUserNotificationCenter,
        didReceiveNotificationResponse: UNNotificationResponse,
        withCompletionHandler: () -> Unit,
    ) {
        take(didReceiveNotificationResponse.actionIdentifier)
        withCompletionHandler()
    }

    fun take(action: String) {
        if (action == OKAY) onOkay()
    }
}
