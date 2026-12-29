package platform.app.storage

import kotlinx.serialization.KSerializer
import platform.app.files.tolerantJson

interface Storage {
    fun read(name: String): String?

    fun write(
        name: String,
        value: String?,
    )
}

class MemoryStorage : Storage {
    private val values = mutableMapOf<String, String>()

    override fun read(name: String): String? = values[name]

    override fun write(
        name: String,
        value: String?,
    ) {
        if (value == null) values.remove(name) else values[name] = value
    }
}

class Saved<T : Any>(
    private val storage: Storage,
    private val name: String,
    private val format: KSerializer<T>,
) {
    fun read(): T? {
        val text = storage.read(name) ?: return null
        val value = runCatching { tolerantJson.decodeFromString(format, text) }.getOrNull()

        if (value == null) {
            storage.write(name, null)
        }

        return value
    }

    fun write(value: T?) = storage.write(name, value?.let { tolerantJson.encodeToString(format, it) })
}
