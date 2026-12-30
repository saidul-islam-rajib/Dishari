package platform.app.account

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.serialization.Serializable
import platform.app.connection.ACCOUNTS
import platform.app.connection.Install
import platform.app.connection.PhoneProof
import platform.app.connection.Problem
import platform.app.connection.Server
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.connection.read
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.io.encoding.Base64

private const val QUICK_KEYS = "quick-keys"
private const val UNKNOWN_KEY = "quick_keys.unknown"
private const val WRONG_KEY = "quick_keys.wrong_key"
private const val CONFLICT = 409

enum class LockState {
    Ready,
    NoLock,
    NotPossible,
}

sealed interface Signature {
    class Given(
        val bytes: ByteArray,
    ) : Signature

    data object Stopped : Signature

    data object KeyGone : Signature
}

interface PhoneLock {
    val state: LockState

    fun createKey(): ByteArray?

    suspend fun sign(
        question: ByteArray,
        reason: String,
    ): Signature

    fun removeKey()
}

object NoPhoneLock : PhoneLock {
    override val state = LockState.NotPossible

    override fun createKey(): ByteArray? = null

    override suspend fun sign(
        question: ByteArray,
        reason: String,
    ): Signature = Signature.KeyGone

    override fun removeKey() = Unit
}

@Serializable
data class QuickOwner(
    val name: String,
)

@Serializable
private data class KeepQuickKey(
    val phone: PhoneProof,
    val publicKey: String,
)

@Serializable
private data class OnlyPhone(
    val phone: PhoneProof,
)

@Serializable
private data class QuickQuestion(
    val question: String,
)

class QuickSignIn(
    safeStorage: Storage,
    private val server: Server,
    private val session: Session,
    private val install: Install,
    private val lock: PhoneLock,
) {
    private val saved = Saved(safeStorage, "quick-sign-in", QuickOwner.serializer())
    private val current = MutableStateFlow(saved.read())

    val owner: StateFlow<QuickOwner?> = current.asStateFlow()

    val lockState: LockState get() = lock.state

    suspend fun turnOn(name: String) {
        val key = lock.createKey() ?: throw refuse(WRONG_KEY)

        try {
            install.withPhone { phone ->
                session.send(QUICK_KEYS) { json(KeepQuickKey(phone, Base64.encode(key))) }
            }
        } catch (refusal: ServerRefusal) {
            lock.removeKey()
            throw refusal
        }
        keep(QuickOwner(name))
    }

    suspend fun turnOff() {
        install.withPhone { phone -> server.send(ACCOUNTS, "$QUICK_KEYS/drop") { json(OnlyPhone(phone)) } }
        forget()
    }

    suspend fun signIn(reason: String) {
        try {
            val phone = install.readProof()
            val asked = server.send(ACCOUNTS, "$QUICK_KEYS/question") { json(OnlyPhone(phone)) }.read<QuickQuestion>()

            when (val signature = lock.sign(Base64.decode(asked.question), reason)) {
                is Signature.Given -> session.signIn(describe(phone, signature))
                Signature.Stopped -> return
                Signature.KeyGone -> throw refuse(UNKNOWN_KEY)
            }
        } catch (refusal: ServerRefusal) {
            if (refusal.has(UNKNOWN_KEY)) forget()
            throw refusal
        }
    }

    private fun describe(
        phone: PhoneProof,
        signature: Signature.Given,
    ) = mapOf(
        "grant_type" to "quick_key",
        "phone_id" to phone.phoneId,
        "phone_secret" to phone.secret,
        "answer" to Base64.encode(signature.bytes),
    )

    private fun forget() {
        lock.removeKey()
        keep(null)
    }

    private fun keep(owner: QuickOwner?) {
        saved.write(owner)
        current.value = owner
    }

    private fun refuse(code: String) = ServerRefusal(CONFLICT, listOf(Problem(code)))
}
