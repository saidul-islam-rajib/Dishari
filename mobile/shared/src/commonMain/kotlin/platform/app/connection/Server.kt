package platform.app.connection

import io.ktor.client.HttpClient
import io.ktor.client.engine.HttpClientEngine
import io.ktor.client.plugins.HttpTimeout
import io.ktor.client.plugins.contentnegotiation.ContentNegotiation
import io.ktor.client.plugins.defaultRequest
import io.ktor.client.request.HttpRequestBuilder
import io.ktor.client.request.request
import io.ktor.client.request.setBody
import io.ktor.client.request.url
import io.ktor.client.statement.HttpResponse
import io.ktor.client.statement.bodyAsBytes
import io.ktor.client.statement.bodyAsText
import io.ktor.http.ContentType
import io.ktor.http.HttpMethod
import io.ktor.http.HttpStatusCode
import io.ktor.http.URLProtocol
import io.ktor.http.Url
import io.ktor.http.appendPathSegments
import io.ktor.http.contentType
import io.ktor.http.isSuccess
import io.ktor.http.takeFrom
import io.ktor.serialization.kotlinx.json.json
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.serialization.Serializable
import platform.app.files.AppFiles
import platform.app.files.tolerantJson
import platform.app.support.Update
import kotlin.time.Duration.Companion.seconds

@Serializable
data class AppDetails(
    val version: String,
    val server: String,
    val answerSeconds: Int,
    val retrySeconds: Int,
    val uploadSeconds: Int,
)

enum class PhoneSystem(
    val header: String,
) {
    Android("android"),
    IPhone("ios"),
}

suspend fun AppFiles.readApp(): AppDetails = tolerantJson.decodeFromString(read("app.json"))

@Serializable
private data class Refused(
    val errors: List<Problem> = emptyList(),
)

private const val API = "api"
private val THIS_DEVICE = setOf("localhost")
private const val SYSTEM_HEADER = "App-System"
private const val VERSION_HEADER = "App-Version"
private const val LOWEST_HEADER = "App-Lowest-Version"
private const val PAUSED_HEADER = "App-Paused"

inline fun <reified T> HttpRequestBuilder.json(body: T) {
    method = HttpMethod.Post
    contentType(ContentType.Application.Json)
    setBody(body)
}

suspend inline fun <reified T> HttpResponse.read(): T =
    try {
        tolerantJson.decodeFromString(bodyAsText())
    } catch (_: IllegalArgumentException) {
        throw ServerRefusal(status.value, listOf(Problem(Problem.UNEXPECTED)))
    }

class Server(
    engine: HttpClientEngine,
    private val app: AppDetails,
    system: PhoneSystem,
    private val update: Update,
) {
    private val connected = MutableStateFlow(true)
    private val paused = MutableStateFlow(false)
    private val client =
        HttpClient(engine) {
            expectSuccess = false
            install(ContentNegotiation) { json(tolerantJson) }
            install(HttpTimeout) { requestTimeoutMillis = app.answerSeconds.seconds.inWholeMilliseconds }
            defaultRequest {
                headers[SYSTEM_HEADER] = system.header
                headers[VERSION_HEADER] = app.version
            }
        }

    init {
        val address = Url(app.server)
        require(address.protocol == URLProtocol.HTTPS || address.host in THIS_DEVICE) { "The server needs https." }
    }

    val isConnected: StateFlow<Boolean> = connected.asStateFlow()

    val isPaused: StateFlow<Boolean> = paused.asStateFlow()

    suspend fun send(
        service: String,
        path: String,
        fill: HttpRequestBuilder.() -> Unit = {},
    ): HttpResponse {
        val response =
            try {
                client
                    .request {
                        url.takeFrom(app.server)
                        url { appendPathSegments(listOf(API, service) + path.split('/')) }
                        fill()
                    }.also { it.bodyAsBytes() }
            } catch (stopped: CancellationException) {
                throw stopped
            } catch (_: Exception) {
                connected.value = false
                throw ServerRefusal(0, listOf(Problem(Problem.NO_CONNECTION)))
            }

        connected.value = true
        paused.value = response.headers[PAUSED_HEADER] != null

        if (!response.status.isSuccess() && response.status != HttpStatusCode.NotModified) {
            val refusal = ServerRefusal(response.status.value, readProblems(response))
            refusal.problems.firstOrNull { it.code == ServerRefusal.TOO_OLD }?.let {
                update.remember(
                    it.readDetail("lowest"),
                )
            }
            throw refusal
        }

        update.remember(response.headers[LOWEST_HEADER])

        return response
    }

    private suspend fun readProblems(response: HttpResponse): List<Problem> =
        runCatching { tolerantJson.decodeFromString<Refused>(response.bodyAsText()).errors }
            .getOrDefault(emptyList())
            .ifEmpty { listOf(Problem(Problem.UNEXPECTED)) }
}
