package platform.app.account

import io.ktor.client.statement.HttpResponse
import io.ktor.http.HttpHeaders
import io.ktor.http.fromHttpToGmtDate
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonPrimitive
import platform.app.agreements.Answers
import platform.app.connection.ACCOUNTS
import platform.app.connection.Install
import platform.app.connection.PhoneProof
import platform.app.connection.Server
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.connection.read
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Instant

enum class NameQuestion {
    None,
    New,
    Owner,
    OtherOwner,
}

@Serializable
data class SignUpState(
    val number: String = "",
    val email: String = "",
    val chosen: Contact? = null,
    val way: String? = null,
    val sentTo: Contact = Contact.Number,
    val sentBy: String = "",
    val requestId: String? = null,
    val digits: Int = 0,
    val channels: List<String> = emptyList(),
    val resendAt: Instant = Instant.DISTANT_PAST,
    val question: NameQuestion = NameQuestion.None,
    val code: String = "",
    val name: String = "",
    val needsSecond: Boolean = false,
    val hasBackup: Boolean = false,
    val secondCode: String = "",
    val backupNumber: String = "",
    val secondRequestId: String? = null,
) {
    val isFilled: Boolean
        get() =
            code.isNotBlank() &&
                (question == NameQuestion.None || name.isNotBlank()) &&
                (!needsSecond || secondCode.isNotBlank())

    val address: String get() = read(sentTo).trim()

    fun read(contact: Contact): String = if (contact == Contact.Email) email else number
}

internal enum class CodePurpose {
    OwnNumber,
    Guardian,
    Backup,
}

@Serializable
internal data class RequestCode(
    val phone: PhoneProof,
    val number: String?,
    val channel: String?,
    val language: String,
    val purpose: CodePurpose = CodePurpose.OwnNumber,
    val email: String? = null,
)

@Serializable
private data class ResendCode(
    val phone: PhoneProof,
    val requestId: String,
    val channel: String,
)

@Serializable
internal data class CodeRequest(
    val requestId: String,
    val digits: Int,
    val channel: String = "",
    val channels: List<String>,
    val resendAt: Instant,
)

class SignUp(
    safeStorage: Storage,
    private val server: Server,
    private val install: Install,
    private val session: Session,
    private val answers: Answers,
    private val now: () -> Instant = Clock.System::now,
) {
    private val saved = Saved(safeStorage, "sign-up", SignUpState.serializer())
    private val current = MutableStateFlow(saved.read() ?: SignUpState())

    val state: StateFlow<SignUpState> = current.asStateFlow()

    fun type(
        number: String = state.value.number,
        email: String = state.value.email,
        code: String = state.value.code,
        name: String = state.value.name,
        secondCode: String = state.value.secondCode,
        backupNumber: String = state.value.backupNumber,
    ) = keep(
        state.value.copy(
            number = number,
            email = email.filterNot(Char::isWhitespace),
            code = code.filter(Char::isLetterOrDigit),
            name = name,
            secondCode = secondCode.filter(Char::isLetterOrDigit),
            backupNumber = backupNumber,
        ),
    )

    fun choose(contact: Contact) = keep(state.value.copy(chosen = contact, way = null))

    fun choose(way: String) = keep(state.value.copy(way = way))

    fun changeAddress() =
        with(state.value) { keep(SignUpState(number = number, email = email, chosen = sentTo, name = name)) }

    fun isNotMine() = keep(state.value.copy(question = NameQuestion.OtherOwner, name = ""))

    fun secondsToWait(at: Instant = now()): Long = (state.value.resendAt - at).inWholeSeconds.coerceAtLeast(0)

    suspend fun askCode(
        language: String,
        contact: Contact = state.value.sentTo,
        channel: String? = state.value.way,
    ) {
        val typed = state.value.read(contact).trim()
        val request = { phone: PhoneProof ->
            when (contact) {
                Contact.Number -> RequestCode(phone, typed, channel, language)
                Contact.Email -> RequestCode(phone, null, channel, language, email = typed)
            }
        }
        val answer =
            install.withPhone { phone ->
                server.send(ACCOUNTS, "codes") {
                    json(request(phone))
                }
            }
        remember(answer, contact)
    }

    suspend fun askAgain(
        channel: String,
        language: String,
    ) {
        val requestId = state.value.requestId ?: return askCode(language, channel = channel)
        val answer =
            try {
                install.withPhone { phone ->
                    server.send(ACCOUNTS, "codes/resend") { json(ResendCode(phone, requestId, channel)) }
                }
            } catch (refusal: ServerRefusal) {
                if (!refusal.has(UNKNOWN_REQUEST)) throw refusal
                return askCode(language, channel = channel)
            }
        remember(answer, state.value.sentTo)
    }

    suspend fun askBackup(language: String) {
        val asked = askForCode(server, install, state.value.backupNumber, language, CodePurpose.Backup)
        keep(state.value.copy(secondRequestId = asked, secondCode = ""))
    }

    fun useApp() = keep(state.value.copy(secondRequestId = null, secondCode = ""))

    suspend fun confirm() {
        val typed = state.value
        val phone = install.readProof()

        try {
            session.signIn(
                buildMap {
                    put("grant_type", "phone_code")
                    put("phone_id", phone.phoneId)
                    put("phone_secret", phone.secret)
                    put("request_id", typed.requestId.orEmpty())
                    put("code", typed.code)
                    if (typed.question != NameQuestion.None) put("name", typed.name.trim())
                    if (typed.question == NameQuestion.OtherOwner) put("not_my_account", "true")
                    if (typed.needsSecond) put("second_code", typed.secondCode)
                    typed.secondRequestId?.let { put("second_request_id", it) }
                },
            )
        } catch (refusal: ServerRefusal) {
            refusal.find(SECOND_NEEDED)?.takeIf { !typed.needsSecond }?.let {
                keep(typed.copy(needsSecond = true, hasBackup = it.details["hasBackup"] == JsonPrimitive(true)))
                return
            }
            val question = findQuestion(refusal, typed)
            if (question == null || question == typed.question) throw refusal
            keep(typed.copy(question = question))
            return
        }

        answers.repeatForNewAccount()
        current.value = SignUpState()
        saved.write(null)
    }

    private fun findQuestion(
        refusal: ServerRefusal,
        typed: SignUpState,
    ): NameQuestion? =
        when {
            refusal.has("accounts.confirm_owner") -> NameQuestion.Owner
            typed.question == NameQuestion.OtherOwner -> null
            refusal.has("accounts.name_needed") -> NameQuestion.New
            else -> null
        }

    private suspend fun remember(
        answer: HttpResponse,
        contact: Contact,
    ) {
        val request = answer.read<CodeRequest>()
        val wait = request.resendAt - readTime(answer)
        keep(
            state.value.copy(
                sentTo = contact,
                sentBy = request.channel,
                requestId = request.requestId,
                digits = request.digits,
                channels = request.channels,
                resendAt = now() + wait,
                code = "",
            ),
        )
    }

    private fun readTime(answer: HttpResponse): Instant =
        runCatching {
            Instant.fromEpochMilliseconds(answer.headers[HttpHeaders.Date]!!.fromHttpToGmtDate().timestamp)
        }.getOrElse { now() }

    private fun keep(next: SignUpState) {
        saved.write(next)
        current.value = next
    }

    private companion object {
        const val SECOND_NEEDED = "second_lock.needed"
        const val UNKNOWN_REQUEST = "codes.unknown_request"
    }
}
