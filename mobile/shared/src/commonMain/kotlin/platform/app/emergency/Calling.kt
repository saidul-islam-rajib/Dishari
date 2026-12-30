package platform.app.emergency

import androidx.compose.ui.platform.UriHandler
import platform.app.riding.KMH_IN_METRES_PER_SECOND
import platform.app.riding.RideNow
import platform.app.settings.SettingValues

private const val EMERGENCY_NUMBER = "emergency.number"
private const val STILL_KMH = "report.still_kmh"

fun cleanNumber(written: String): String {
    val digits = written.filter { it in '0'..'9' }
    return if (digits.isNotEmpty() && written.trimStart().startsWith('+')) "+$digits" else digits
}

fun SettingValues.emergencyNumber(): String =
    cleanNumber(text(EMERGENCY_NUMBER)).ifEmpty { cleanNumber(builtInText(EMERGENCY_NUMBER)) }

fun UriHandler.dial(number: String): Boolean =
    try {
        openUri("tel:${cleanNumber(number)}")
        true
    } catch (_: IllegalArgumentException) {
        false
    }

fun RideNow.isStill(settings: SettingValues): Boolean =
    (moment.position?.speed ?: 0.0) * KMH_IN_METRES_PER_SECOND < settings.number(STILL_KMH)
