package platform.app.settings

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.serialization.Serializable
import platform.app.emergency.SecretSign
import platform.app.looks.Look
import platform.app.looks.TextSize
import platform.app.riding.Seat
import platform.app.riding.Vehicle
import platform.app.signals.SignalWay
import platform.app.storage.Saved
import platform.app.storage.Storage

@Serializable
data class Preferences(
    val language: String? = null,
    val look: Look = Look.System,
    val textSize: TextSize = TextSize.Normal,
    val signals: Set<SignalWay> = setOf(SignalWay.Voice),
    val muted: Set<String> = emptySet(),
    val filesOnMobile: Boolean = false,
    val keepsScreenOn: Boolean = false,
    val checksSafety: Boolean = true,
    val shakesForHelp: Boolean = false,
    val hasSiren: Boolean = true,
    val secretSign: SecretSign = SecretSign.None,
    val vehicle: Vehicle? = null,
    val seat: Seat = Seat.Driver,
)

interface PreferenceStore {
    val current: StateFlow<Preferences>

    fun change(next: Preferences)
}

class MemoryPreferences(
    start: Preferences = Preferences(),
) : PreferenceStore {
    override val current = MutableStateFlow(start)

    override fun change(next: Preferences) {
        current.value = next
    }
}

class SavedPreferences(
    storage: Storage,
) : PreferenceStore {
    private val saved = Saved(storage, "preferences", Preferences.serializer())

    override val current = MutableStateFlow(saved.read() ?: Preferences())

    override fun change(next: Preferences) {
        saved.write(next)
        current.value = next
    }
}
