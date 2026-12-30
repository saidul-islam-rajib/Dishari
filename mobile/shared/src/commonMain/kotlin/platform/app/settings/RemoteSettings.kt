package platform.app.settings

import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.serialization.Serializable
import platform.app.connection.ACCOUNTS
import platform.app.connection.Server
import platform.app.connection.ServerRefusal
import platform.app.connection.read
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Duration.Companion.seconds

@Serializable
data class SavedSettings(
    val tag: String? = null,
    val values: Map<String, String> = emptyMap(),
)

class SettingValues(
    private val builtIn: Map<String, String>,
    private val received: Map<String, String> = emptyMap(),
) {
    val all: Map<String, String> get() = builtIn + received

    fun text(key: String): String = received[key] ?: builtIn.getValue(key)

    fun builtInText(key: String): String = builtIn.getValue(key)

    fun number(key: String): Double = received[key]?.toDoubleOrNull() ?: builtIn.getValue(key).toDouble()

    fun wholeNumber(key: String): Int = received[key]?.toIntOrNull() ?: builtIn.getValue(key).toInt()

    fun isOn(key: String): Boolean = received[key]?.toBooleanStrictOrNull() ?: builtIn.getValue(key).toBooleanStrict()
}

class RemoteSettings(
    private val server: Server,
    storage: Storage,
    private val builtIn: Map<String, String>,
    private val retrySeconds: Int,
) {
    private val saved = Saved(storage, "settings", SavedSettings.serializer())
    private var last = saved.read() ?: SavedSettings()
    private val current = MutableStateFlow(SettingValues(builtIn, last.values))

    val values: StateFlow<SettingValues> = current.asStateFlow()

    suspend fun refresh() {
        val answer = server.send(ACCOUNTS, "settings") { last.tag?.let { headers[HttpHeaders.IfNoneMatch] = it } }

        if (answer.status != HttpStatusCode.NotModified) {
            last = SavedSettings(answer.headers[HttpHeaders.ETag], answer.read())
            saved.write(last)
            current.value = SettingValues(builtIn, last.values)
        }
    }

    suspend fun keepFresh() {
        while (true) {
            try {
                refresh()
            } catch (_: ServerRefusal) {
            }

            val wait = if (server.isConnected.value) values.value.wholeNumber(REFRESH_SECONDS) else retrySeconds
            delay(wait.seconds)
        }
    }

    private companion object {
        const val REFRESH_SECONDS = "apps.refresh_seconds"
    }
}
