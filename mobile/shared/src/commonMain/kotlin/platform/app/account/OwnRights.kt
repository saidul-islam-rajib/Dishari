package platform.app.account

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.io.IOException
import kotlinx.serialization.builtins.SetSerializer
import kotlinx.serialization.builtins.serializer
import platform.app.connection.ServerRefusal
import platform.app.connection.read
import platform.app.shared.Waits
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.seconds

class OwnRights(
    storage: Storage,
    private val session: Session,
    private val retrySeconds: Int,
) {
    private val saved = Saved(storage, "own-rights", SetSerializer(String.serializer()))
    private val current =
        MutableStateFlow(
            saved
                .read()
                .orEmpty()
                .takeIf { session.state.value.isSignedIn }
                .orEmpty(),
        )

    val all: StateFlow<Set<String>> = current.asStateFlow()

    suspend fun keepFresh() =
        session.state
            .map { it.isSignedIn }
            .distinctUntilChanged()
            .collectLatest { isSignedIn -> if (isSignedIn) follow() else keep(emptySet()) }

    private suspend fun follow() {
        var waits = Waits(retrySeconds.seconds)

        while (true) {
            if (tryRead()) {
                waits = Waits(retrySeconds.seconds)
                delay(READ_EVERY)
            } else {
                delay(waits.next())
            }
        }
    }

    private suspend fun tryRead(): Boolean =
        try {
            keep(session.send("account/permissions").read())
            true
        } catch (_: ServerRefusal) {
            false
        }

    private fun keep(next: Set<String>) {
        if (next == current.value && next == saved.read().orEmpty()) return
        current.value = next

        try {
            saved.write(next)
        } catch (_: IOException) {
        }
    }

    private companion object {
        val READ_EVERY = 1.hours
    }
}
