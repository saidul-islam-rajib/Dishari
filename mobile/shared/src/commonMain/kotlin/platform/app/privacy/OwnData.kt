package platform.app.privacy

import io.ktor.http.HttpMethod
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.io.files.Path
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import platform.app.account.Account
import platform.app.account.CodeRequest
import platform.app.account.RequestCode
import platform.app.account.Session
import platform.app.connection.ACCOUNTS
import platform.app.connection.Install
import platform.app.connection.PhoneProof
import platform.app.connection.Server
import platform.app.connection.json
import platform.app.connection.read
import platform.app.files.AppFiles
import platform.app.files.tolerantJson
import platform.app.reporting.ShotFolder
import kotlin.time.Clock
import kotlin.time.Instant

const val DATA_FILE = "my-data.json"

@Serializable
data class DataSource(
    val name: String,
    val service: String,
    val path: String,
)

@Serializable
data class KeptThing(
    val key: String,
    val days: String? = null,
)

@Serializable
data class PrivacyFacts(
    val sources: List<DataSource>,
    val kept: List<KeptThing>,
)

suspend fun AppFiles.readPrivacy(): PrivacyFacts = tolerantJson.decodeFromString(read("privacy.json"))

@Serializable
private data class CloseAccount(
    val phone: PhoneProof,
    val requestId: String,
    val code: String,
)

class OwnData(
    private val session: Session,
    private val server: Server,
    private val install: Install,
    private val folder: ShotFolder,
    private val sources: List<DataSource>,
    private val now: () -> Instant = Clock.System::now,
) {
    private val request = MutableStateFlow<String?>(null)

    val requestId: StateFlow<String?> = request.asStateFlow()

    init {
        folder.keepOnly(emptySet())
    }

    suspend fun collect(): Path {
        val parts = sources.associate { it.name to session.send(it.path, it.service).read<JsonObject>() }
        val all = JsonObject(mapOf("madeAt" to JsonPrimitive(now().toString())) + parts)
        folder.write(DATA_FILE, readable.encodeToString(JsonObject.serializer(), all).encodeToByteArray())
        return folder.find(DATA_FILE)
    }

    suspend fun askToClose(
        account: Account,
        language: String,
    ) {
        request.value =
            install
                .withPhone { phone ->
                    server.send(ACCOUNTS, "codes") {
                        json(
                            RequestCode(
                                phone,
                                account.number,
                                null,
                                language,
                                email = account.email.takeIf { account.number == null },
                            ),
                        )
                    }
                }.read<CodeRequest>()
                .requestId
    }

    fun stay() {
        request.value = null
    }

    suspend fun close(code: String) {
        val asked = request.value ?: return
        install.withPhone { phone ->
            session.send("account/data/delete") {
                json(CloseAccount(phone, asked, code.trim()))
                method = HttpMethod.Post
            }
        }
        folder.keepOnly(emptySet())
        request.value = null
        session.forget()
    }

    private companion object {
        val readable = Json { prettyPrint = true }
    }
}
