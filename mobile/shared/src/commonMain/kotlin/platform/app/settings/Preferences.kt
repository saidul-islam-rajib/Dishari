package platform.app.settings

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.serialization.Serializable
import platform.app.looks.Look
import platform.app.looks.TextSize

@Serializable
data class Preferences(
    val language: String? = null,
    val look: Look = Look.System,
    val textSize: TextSize = TextSize.Normal,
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
