package platform.app

import io.ktor.client.engine.mock.MockRequestHandleScope
import io.ktor.client.engine.mock.toByteArray
import io.ktor.client.request.HttpRequestData
import io.ktor.client.request.HttpResponseData
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import io.ktor.http.parseUrlEncodedParameters
import kotlinx.io.IOException

class FakeAccounts {
    val sent = mutableListOf<Pair<String, String>>()
    val refusals = mutableMapOf<String, ArrayDeque<Pair<HttpStatusCode, String>>>()
    var isOnline = true
    var knownName: String? = null
    var resendAt = "2020-01-01T00:00:00Z"
    var channels = """["Sms", "Call", "Pigeon"]"""
    var settings = """{ "support.number": "16000" }"""
    var sentBy = "WhatsApp"
    private var tokens = 0
    private var requests = 0

    fun refuse(
        path: String,
        vararg codes: String,
        status: HttpStatusCode = HttpStatusCode.BadRequest,
    ) = codes.forEach { refusals.getOrPut(path, ::ArrayDeque).add(status to it) }

    fun find(path: String): List<String> = sent.filter { it.first == path }.map { it.second }

    val answer: Answer = { reply(it) }

    private suspend fun MockRequestHandleScope.reply(request: HttpRequestData): HttpResponseData {
        val path = request.url.encodedPath.removePrefix("/api/accounts/")
        val body = request.body.toByteArray().decodeToString()
        if (!isOnline) throw IOException("no internet")
        sent += path to body
        refusals[path]?.removeFirstOrNull()?.let { (status, code) -> return problem(code, status) }

        return when (path) {
            "phones" -> json("""{ "phoneId": "p1" }""")
            "codes", "codes/resend" -> json(describeRequest())
            "connect/token" -> exchange(body)
            "account" -> json("""{ "id": "a1", "name": "Salma", "number": "+8801700000000" }""")
            "account/age" -> json("""{ "stated": true, "needsGuardian": false }""")
            "account/children" -> json("[]")
            "settings" -> json(settings)
            else -> json("{}")
        }
    }

    private fun MockRequestHandleScope.exchange(body: String): HttpResponseData {
        val form = body.parseUrlEncodedParameters()
        val isNew = form["not_my_account"] == "true"

        return when {
            form["grant_type"] == "refresh_token" -> json(describeTokens())
            form["code"] != "123456" -> problem("codes.wrong", details = """{ "triesLeft": 4 }""")
            knownName == null && form["name"] == null -> problem("accounts.name_needed")
            knownName != null && !isNew && form["name"] != knownName -> problem("accounts.confirm_owner")
            else -> json(describeTokens())
        }
    }

    private fun MockRequestHandleScope.problem(
        code: String,
        status: HttpStatusCode = HttpStatusCode.BadRequest,
        details: String = "{}",
    ) = json("""{ "errors": [{ "code": "$code", "details": $details }] }""", status)

    private fun describeTokens() = """{ "access_token": "t${++tokens}", "refresh_token": "r$tokens" }"""

    private fun describeRequest() =
        """{ "requestId": "q${++requests}", "digits": 6, "channel": "$sentBy", "channels": $channels,
            "expiresAt": "2020-01-01T00:05:00Z", "resendAt": "$resendAt" }"""
}
