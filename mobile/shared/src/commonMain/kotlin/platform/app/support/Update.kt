package platform.app.support

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import platform.app.storage.Storage

class Update(
    private val storage: Storage,
    private val version: String,
) {
    private val current = MutableStateFlow(storage.read(NAME).takeIf { isOlder(version, it) })

    val needed: StateFlow<String?> = current.asStateFlow()

    fun remember(lowest: String?) {
        if (lowest != current.value) {
            storage.write(NAME, lowest)
            current.value = lowest
        }
    }

    companion object {
        private const val NAME = "update"

        fun isOlder(
            version: String,
            lowest: String?,
        ): Boolean {
            val own = readNumbers(version)
            val needed = readNumbers(lowest.orEmpty()) ?: return false
            val differing = own?.zip(needed)?.firstOrNull { (first, second) -> first != second }
            return differing != null && differing.first < differing.second
        }

        private fun readNumbers(version: String): List<Int>? =
            version
                .split('-', '+')[0]
                .split('.')
                .map { it.toIntOrNull() ?: return null }
                .takeIf { it.size == PARTS }

        private const val PARTS = 3
    }
}
