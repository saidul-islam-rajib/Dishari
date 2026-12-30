package platform.app

import io.ktor.client.engine.mock.MockRequestHandleScope
import io.ktor.client.engine.mock.toByteArray
import io.ktor.client.request.HttpRequestData
import io.ktor.client.request.HttpResponseData
import io.ktor.http.HttpMethod
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.io.IOException

class FakeMoney {
    val sent = mutableListOf<Pair<String, String>>()
    val answers =
        mutableMapOf(
            "receipts" to """{ "items": [], "hasMore": false }""",
            "cards" to "[]",
        )
    val refusals = mutableMapOf<String, ArrayDeque<String>>()
    var isOnline = true
    private val people = FakeIdentity()

    val answer: Answer = { reply(it) }

    fun find(path: String): List<String> = sent.filter { it.first == path }.map { it.second }

    fun refuse(
        path: String,
        code: String,
    ) = refusals.getOrPut(path, ::ArrayDeque).add(code)

    private suspend fun MockRequestHandleScope.reply(request: HttpRequestData): HttpResponseData {
        val path = request.url.encodedPath.removePrefix("/api/")
        if (!path.startsWith("payments/")) return people.answer(this, request)
        if (!isOnline) throw IOException("no internet")

        val name = path.removePrefix("payments/")
        val query = request.url.encodedQuery
        sent += name to
            if (request.method == HttpMethod.Get) query else request.body.toByteArray().decodeToString()
        refusals[name]?.removeFirstOrNull()?.let {
            return json("""{ "errors": [{ "code": "$it" }] }""", HttpStatusCode.Conflict)
        }
        return answers[if (query.isEmpty()) name else "$name?"]?.let { json(it) }
            ?: json("""{ "errors": [{ "code": "receipts.unknown" }] }""", HttpStatusCode.NotFound)
    }
}
