package platform.app.connection

import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.Serializable
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.io.encoding.Base64
import kotlin.uuid.Uuid

@Serializable
data class InstallDetails(
    val installId: String,
    val secret: String,
    val phoneId: String? = null,
    val registeredVersion: String? = null,
)

@Serializable
data class PhoneProof(
    val phoneId: String,
    val secret: String,
)

@Serializable
private data class RegisterPhone(
    val installId: String,
    val secret: String,
    val system: String,
    val appVersion: String,
)

@Serializable
private data class RegisteredPhone(
    val phoneId: String,
)

fun interface RandomBytes {
    fun next(count: Int): ByteArray
}

private const val SECRET_BYTES = 32
private const val ID_BYTES = 16
private const val NOT_RECOGNISED = "phones.not_recognised"
private const val TAKEN = "phones.install_id_in_use"

const val ACCOUNTS = "accounts"

class Install(
    safeStorage: Storage,
    private val random: RandomBytes,
    private val server: Server,
    private val app: AppDetails,
    private val system: PhoneSystem,
) {
    private val saved = Saved(safeStorage, "install", InstallDetails.serializer())
    private val lock = Mutex()

    private fun readDetails(): InstallDetails = saved.read() ?: create()

    private fun create(): InstallDetails =
        InstallDetails(
            installId = Uuid.fromByteArray(random.next(ID_BYTES)).toString(),
            secret = Base64.UrlSafe.withPadding(Base64.PaddingOption.ABSENT).encode(random.next(SECRET_BYTES)),
        ).also(saved::write)

    suspend fun readProof(): PhoneProof =
        lock.withLock {
            val details = readDetails()
            val phoneId =
                details.phoneId?.takeIf { details.registeredVersion == app.version }
                    ?: return@withLock registerOrStartAgain(details)
            PhoneProof(phoneId, details.secret)
        }

    suspend fun <T> withPhone(use: suspend (PhoneProof) -> T): T =
        try {
            use(readProof())
        } catch (refusal: ServerRefusal) {
            if (!refusal.has(NOT_RECOGNISED)) throw refusal
            forgetPhone()
            use(readProof())
        }

    private suspend fun forgetPhone() = lock.withLock { saved.write(readDetails().copy(phoneId = null)) }

    private suspend fun registerOrStartAgain(details: InstallDetails): PhoneProof =
        try {
            register(details)
        } catch (refusal: ServerRefusal) {
            if (!refusal.has(TAKEN)) throw refusal
            register(create())
        }

    private suspend fun register(details: InstallDetails): PhoneProof {
        val answer =
            server.send(ACCOUNTS, "phones") {
                json(RegisterPhone(details.installId, details.secret, system.name, app.version))
            }
        val phoneId = answer.read<RegisteredPhone>().phoneId
        saved.write(details.copy(phoneId = phoneId, registeredVersion = app.version))
        return PhoneProof(phoneId, details.secret)
    }
}
