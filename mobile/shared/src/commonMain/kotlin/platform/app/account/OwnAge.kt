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

private const val AGE = "account/age"
private const val CHILDREN = "account/children"
private const val WRONG_DATE = "ages.wrong_date"
private const val INVALID = 400

@Serializable
data class Age(
    val stated: Boolean = false,
    val needsGuardian: Boolean = false,
) {
    val isReady: Boolean get() = stated && !needsGuardian
}

@Serializable
data class Child(
    val accountId: String,
    val name: String? = null,
)

@Serializable
private data class BirthDate(
    val birthDate: String,
)

@Serializable
private data class GuardianCode(
    val phone: PhoneProof,
    val requestId: String,
    val code: String,
)

@Serializable
private data class LeftChild(
    val accountId: String,
)

class OwnAge(
    private val session: Session,
    private val server: Server,
    private val install: Install,
) {
    private val current = MutableStateFlow<Age?>(null)
    private val request = MutableStateFlow<String?>(null)
    private val others = MutableStateFlow<List<Child>>(emptyList())

    val state: StateFlow<Age?> = current.asStateFlow()

    val requestId: StateFlow<String?> = request.asStateFlow()

    val children: StateFlow<List<Child>> = others.asStateFlow()

    suspend fun read(): Age = session.send(AGE).read<Age>().also { current.value = it }

    suspend fun readChildren() {
        others.value = session.send(CHILDREN).read()
    }

    suspend fun give(
        year: String,
        month: String,
        day: String,
    ) {
        val date = listOf(year.padStart(YEAR_DIGITS, '0'), month.padStart(2, '0'), day.padStart(2, '0'))

        try {
            current.value = session.send(AGE) { json(BirthDate(date.joinToString("-"))) }.read()
        } catch (refusal: ServerRefusal) {
            throw if (refusal.status == INVALID) ServerRefusal(INVALID, listOf(Problem(WRONG_DATE))) else refusal
        }
    }

    suspend fun askGuardian(
        number: String,
        language: String,
    ) {
        val answer =
            install.withPhone { phone ->
                server.send(ACCOUNTS, "codes") {
                    json(RequestCode(phone, number.trim(), null, language, CodePurpose.Guardian))
                }
            }
        request.value = answer.read<CodeRequest>().requestId
    }

    fun changeGuardian() {
        request.value = null
    }

    suspend fun confirmGuardian(code: String) {
        val asked = request.value ?: return
        current.value =
            install.withPhone { phone ->
                session.send("account/guardian") { json(GuardianCode(phone, asked, code.trim())) }.read<Age>()
            }
        request.value = null
    }

    suspend fun leave(child: Child) {
        session.send("$CHILDREN/stop") { json(LeftChild(child.accountId)) }
        others.value -= child
    }

    private companion object {
        const val YEAR_DIGITS = 4
    }
}
