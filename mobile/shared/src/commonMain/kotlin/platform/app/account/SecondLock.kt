package platform.app.account

import io.ktor.http.HttpMethod
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.serialization.Serializable
import platform.app.connection.Install
import platform.app.connection.Server
import platform.app.connection.json
import platform.app.connection.read

private const val SECOND_LOCK = "account/second-lock"

@Serializable
data class SecondLockFacts(
    val isOn: Boolean = false,
    val spareCodesLeft: Int = 0,
    val backupNumber: String? = null,
)

@Serializable
data class SecondLockKey(
    val key: String,
    val address: String,
)

@Serializable
private data class SpareCodes(
    val codes: List<String>,
)

@Serializable
private data class SecondCode(
    val code: String,
)

data class SecondLockState(
    val facts: SecondLockFacts? = null,
    val key: SecondLockKey? = null,
    val spareCodes: List<String> = emptyList(),
    val requestId: String? = null,
)

class SecondLock(
    private val session: Session,
    private val server: Server,
    private val install: Install,
) {
    private val current = MutableStateFlow(SecondLockState())

    val state: StateFlow<SecondLockState> = current.asStateFlow()

    suspend fun read() {
        val facts = session.send(SECOND_LOCK).read<SecondLockFacts>()
        current.update { it.copy(facts = facts) }
    }

    suspend fun prepare() {
        val key = session.send(SECOND_LOCK) { method = HttpMethod.Post }.read<SecondLockKey>()
        current.update { it.copy(key = key) }
    }

    fun stop() = current.update { it.copy(key = null) }

    suspend fun turnOn(code: String) {
        val spare = session.send("$SECOND_LOCK/on") { json(SecondCode(code.trim())) }.read<SpareCodes>()
        current.update { it.copy(key = null, spareCodes = spare.codes) }
        read()
    }

    fun forgetSpareCodes() = current.update { it.copy(spareCodes = emptyList()) }

    suspend fun turnOff(code: String) {
        session.send("$SECOND_LOCK/off") { json(SecondCode(code.trim())) }
        current.value = SecondLockState()
        read()
    }

    suspend fun askBackup(
        number: String,
        language: String,
    ) {
        val asked = askForCode(server, install, number, language, CodePurpose.Backup)
        current.update { it.copy(requestId = asked) }
    }

    fun changeBackup() = current.update { it.copy(requestId = null) }

    suspend fun confirmBackup(code: String) {
        val asked = state.value.requestId ?: return
        install.withPhone { phone ->
            session.send("$SECOND_LOCK/backup") {
                json(NumberCode(phone, asked, code.trim()))
                method = HttpMethod.Put
            }
        }
        changeBackup()
        read()
    }
}
