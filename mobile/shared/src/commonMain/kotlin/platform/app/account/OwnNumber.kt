package platform.app.account

import io.ktor.http.HttpMethod
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import platform.app.connection.ACCOUNTS
import platform.app.connection.Install
import platform.app.connection.Server
import platform.app.connection.json
import platform.app.connection.read

class OwnNumber(
    private val session: Session,
    private val server: Server,
    private val install: Install,
) {
    private val request = MutableStateFlow<String?>(null)

    val requestId: StateFlow<String?> = request.asStateFlow()

    suspend fun ask(
        number: String,
        language: String,
    ) {
        request.value = askForCode(server, install, number, language, CodePurpose.OwnNumber)
    }

    fun change() {
        request.value = null
    }

    suspend fun confirm(code: String) {
        val asked = request.value ?: return
        install.withPhone { phone ->
            session.send("account/number") {
                json(NumberCode(phone, asked, code.trim()))
                method = HttpMethod.Put
            }
        }
        request.value = null
        session.readAccount()
    }
}

internal suspend fun askForCode(
    server: Server,
    install: Install,
    number: String,
    language: String,
    purpose: CodePurpose,
): String =
    install
        .withPhone { phone ->
            server.send(ACCOUNTS, "codes") { json(RequestCode(phone, number.trim(), null, language, purpose)) }
        }.read<CodeRequest>()
        .requestId
