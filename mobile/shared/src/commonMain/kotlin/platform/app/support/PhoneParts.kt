package platform.app.support

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import platform.app.storage.Storage

enum class PhonePart {
    Location,
    Motion,
    Vibration,
}

class PhoneParts(
    private val storage: Storage,
    val missing: Set<PhonePart>,
) {
    private val summary = missing.sorted().joinToString { it.name }
    private val unseen = MutableStateFlow(summary.isNotEmpty() && storage.read(NAME) != summary)

    val isNews: StateFlow<Boolean> = unseen.asStateFlow()

    fun markSeen() {
        storage.write(NAME, summary)
        unseen.value = false
    }

    private companion object {
        const val NAME = "missing-parts"
    }
}
