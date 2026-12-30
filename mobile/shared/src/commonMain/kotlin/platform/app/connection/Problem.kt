package platform.app.connection

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.contentOrNull
import platform.app.texts.Texts

@Serializable
data class Problem(
    val code: String,
    val field: String? = null,
    val details: JsonObject = JsonObject(emptyMap()),
) {
    fun readDetail(name: String): String? = (details[name] as? JsonPrimitive)?.contentOrNull

    fun explain(texts: Texts): String =
        texts.write(
            if (texts.knows(code)) code else UNEXPECTED,
            details.mapValues { (_, value) -> (value as? JsonPrimitive)?.content ?: value.toString() },
        )

    companion object {
        const val UNEXPECTED = "request.unexpected"
        const val NO_CONNECTION = "app.no_connection"
    }
}

class ServerRefusal(
    val status: Int,
    val problems: List<Problem>,
) : Exception(problems.joinToString { it.code }) {
    val isOffline: Boolean get() = status == 0

    val isSignedOut: Boolean get() = status == UNAUTHORIZED

    fun has(code: String): Boolean = find(code) != null

    fun find(code: String): Problem? = problems.find { it.code == code }

    companion object {
        private const val UNAUTHORIZED = 401
        const val TOO_OLD = "request.update_app"
        const val PAUSED = "request.paused"

        fun signedOut() = ServerRefusal(UNAUTHORIZED, listOf(Problem("sessions.ended")))
    }
}
