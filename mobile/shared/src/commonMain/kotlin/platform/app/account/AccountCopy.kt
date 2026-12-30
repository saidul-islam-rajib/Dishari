package platform.app.account

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.io.IOException
import platform.app.connection.ServerRefusal
import platform.app.shared.Waits
import platform.app.storage.Saved
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.seconds

class AccountCopy<T : Any>(
    private val saved: Saved<T>,
    private val empty: T,
    private val session: Session,
    private val retrySeconds: Int,
    private val read: suspend () -> T,
) {
    private val current = MutableStateFlow(saved.read()?.takeIf { session.state.value.isSignedIn } ?: empty)

    val now: StateFlow<T> = current.asStateFlow()

    suspend fun keepFresh() =
        session.state
            .map { it.isSignedIn }
            .distinctUntilChanged()
            .collectLatest { isSignedIn -> if (isSignedIn) follow() else keep(empty) }

    suspend fun keepForOwner() =
        session.state
            .map { it.isSignedIn }
            .distinctUntilChanged()
            .collect { isSignedIn -> if (!isSignedIn) keep(empty) }

    suspend fun refresh() = keep(read())

    suspend fun tryRefresh(): Boolean =
        try {
            refresh()
            true
        } catch (_: ServerRefusal) {
            false
        }

    fun keep(next: T) {
        if (next == current.value && next == (saved.read() ?: empty)) return
        current.value = next

        try {
            saved.write(next)
        } catch (_: IOException) {
        }
    }

    private suspend fun follow() {
        var waits = Waits(retrySeconds.seconds)

        while (true) {
            if (tryRefresh()) {
                waits = Waits(retrySeconds.seconds)
                delay(READ_EVERY)
            } else {
                delay(waits.next())
            }
        }
    }

    private companion object {
        val READ_EVERY = 1.hours
    }
}
