package platform.app.account

import io.ktor.client.request.HttpRequestBuilder
import io.ktor.client.request.bearerAuth
import io.ktor.client.request.forms.FormDataContent
import io.ktor.client.request.setBody
import io.ktor.client.statement.HttpResponse
import io.ktor.http.HttpMethod
import io.ktor.http.HttpStatusCode
import io.ktor.http.Parameters
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import platform.app.connection.ACCOUNTS
import platform.app.connection.Server
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.connection.read
import platform.app.storage.Saved
import platform.app.storage.Storage

@Serializable
data class Account(
    val id: String,
    val name: String,
    val number: String? = null,
    val email: String? = null,
)

@Serializable
private data class SavedSession(
    val refresh: String,
    val account: Account? = null,
)

@Serializable
private data class Tokens(
    @SerialName("access_token") val access: String,
    @SerialName("refresh_token") val refresh: String,
)

@Serializable
private class NoBody

data class SessionState(
    val isSignedIn: Boolean,
    val account: Account? = null,
    val wasEnded: Boolean = false,
)

class Session(
    safeStorage: Storage,
    private val server: Server,
) {
    private val saved = Saved(safeStorage, "session", SavedSession.serializer())
    private val lock = Mutex()
    private var access: String? = null
    private val current =
        MutableStateFlow(saved.read().let { SessionState(isSignedIn = it != null, account = it?.account) })

    val state: StateFlow<SessionState> = current.asStateFlow()

    suspend fun signIn(values: Map<String, String>) {
        lock.withLock { exchange(values) }
        current.value = SessionState(isSignedIn = true)
    }

    suspend fun readAccount() {
        val account = send("account").read<Account>()
        saved.read()?.let { saved.write(it.copy(account = account)) }
        current.value = current.value.copy(account = account)
    }

    suspend fun signOut(everywhere: Boolean = false) {
        send(if (everywhere) "sessions/sign-out-everywhere" else "sessions/sign-out") { json(NoBody()) }
        end(wasEnded = false)
    }

    fun forget() = end(wasEnded = false)

    suspend fun send(
        path: String,
        service: String = ACCOUNTS,
        fill: HttpRequestBuilder.() -> Unit = {},
    ): HttpResponse {
        val used = access ?: renew(null)

        return try {
            sendWith(used, service, path, fill)
        } catch (refusal: ServerRefusal) {
            if (!refusal.isSignedOut) throw refusal
            sendWith(renew(used), service, path, fill)
        }
    }

    private suspend fun sendWith(
        token: String,
        service: String,
        path: String,
        fill: HttpRequestBuilder.() -> Unit,
    ): HttpResponse =
        server.send(service, path) {
            bearerAuth(token)
            fill()
        }

    private suspend fun renew(used: String?): String =
        lock.withLock {
            access?.takeIf { it != used }?.let { return@withLock it }
            val refresh = saved.read()?.refresh ?: throw ServerRefusal.signedOut()

            try {
                exchange(mapOf("grant_type" to "refresh_token", "refresh_token" to refresh))
            } catch (refusal: ServerRefusal) {
                if (refusal.status in REFUSALS) {
                    end(wasEnded = true)
                    throw ServerRefusal.signedOut()
                }

                throw refusal
            }
        }

    private suspend fun exchange(values: Map<String, String>): String {
        val answer =
            server.send(ACCOUNTS, "connect/token") {
                method = HttpMethod.Post
                setBody(FormDataContent(Parameters.build { values.forEach { (name, value) -> append(name, value) } }))
            }
        val tokens = answer.read<Tokens>()
        saved.write(SavedSession(tokens.refresh, saved.read()?.account))
        access = tokens.access
        return tokens.access
    }

    private fun end(wasEnded: Boolean) {
        saved.write(null)
        access = null
        current.value = SessionState(isSignedIn = false, wasEnded = wasEnded)
    }

    private companion object {
        val REFUSALS = listOf(HttpStatusCode.BadRequest.value, HttpStatusCode.Unauthorized.value)
    }
}
