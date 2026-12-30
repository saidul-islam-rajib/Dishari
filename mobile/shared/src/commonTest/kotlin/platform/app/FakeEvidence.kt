package platform.app

import io.ktor.client.engine.mock.MockRequestHandleScope
import io.ktor.client.engine.mock.respond
import io.ktor.client.engine.mock.toByteArray
import io.ktor.client.request.HttpRequestData
import io.ktor.client.request.HttpResponseData
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpMethod
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import io.ktor.http.headersOf
import kotlinx.io.IOException
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.int
import kotlinx.serialization.json.jsonPrimitive
import platform.app.files.fingerprintOf
import platform.app.files.fingerprintOfParts
import platform.app.files.tolerantJson

class FakeEvidence {
    private class Kept(
        val plan: JsonObject,
        var state: String = "Open",
        val parts: MutableMap<Int, ByteArray> = mutableMapOf(),
    )

    private val uploads = mutableMapOf<String, Kept>()
    private val refusals = ArrayDeque<Triple<String, HttpStatusCode, String>>()
    val reports = mutableMapOf<String, String>()
    val visits = mutableMapOf<String, String>()
    val rides = mutableMapOf<String, String>()
    val asked = mutableListOf<String>()
    val deleted = mutableListOf<String>()
    var stateAfter = "Received"
    var refusal: String? = null
    var isOnline = true
    var age = """{ "stated": true, "needsGuardian": false }"""
    var account = "a1"

    val finished: Map<String, ByteArray>
        get() =
            uploads.filterValues { it.state == "Received" }.mapValues { (_, upload) ->
                upload.parts.entries
                    .sortedBy { it.key }
                    .fold(ByteArray(0)) { all, part -> all + part.value }
            }

    fun refuse(
        path: String,
        code: String,
        status: HttpStatusCode,
        details: String = "{}",
    ) = refusals.add(Triple(path, status, """{ "errors": [{ "code": "$code", "details": $details }] }"""))

    fun setState(
        id: String,
        state: String,
    ) {
        uploads.getValue(id).state = state
    }

    val answer: Answer = { reply(it) }

    private suspend fun MockRequestHandleScope.reply(request: HttpRequestData): HttpResponseData {
        if (!isOnline) throw IOException("no internet")
        val path = request.url.encodedPath.removePrefix("/api/")
        val body = request.body.toByteArray()
        asked += path
        refusals.firstOrNull { path.matches(Regex(it.first)) }?.let {
            refusals.remove(it)
            return json(it.third, it.second)
        }

        return when {
            path.endsWith("connect/token") -> json("""{ "access_token": "a", "refresh_token": "r" }""")
            path == "accounts/account" -> json("""{ "id": "$account", "name": "Salma" }""")
            path == "accounts/account/age" -> json(age)
            path == "evidence/reports" -> json("{}").also { reports[readId(body)] = body.decodeToString() }
            path == "evidence/visits" -> json("{}").also { visits[readId(body)] = body.decodeToString() }
            path == "evidence/rides" -> json("{}").also { rides[readId(body)] = body.decodeToString() }
            path == "evidence/uploads" -> json(start(body))
            path == "evidence/uploads/delete" -> json("{}").also { deleted += readId(body) }
            request.method == HttpMethod.Get && path.startsWith("evidence/uploads/") -> show(path.split('/'))
            path == "evidence/uploads/finish" -> json(finish(readId(body)))
            path.startsWith("evidence/uploads/") -> keepPart(path.split('/'), body, request)
            else -> json("{}")
        }
    }

    private fun read(body: ByteArray) = tolerantJson.decodeFromString<JsonObject>(body.decodeToString())

    private fun readId(body: ByteArray) =
        read(body)
            .getValue("id")
            .jsonPrimitive.content

    private fun start(body: ByteArray): String {
        val plan = read(body)
        val upload = uploads.getOrPut(readId(body)) { Kept(plan) }
        check(upload.plan == plan)
        return describe(upload)
    }

    private fun MockRequestHandleScope.keepPart(
        path: List<String>,
        body: ByteArray,
        request: HttpRequestData,
    ): HttpResponseData {
        check(request.headers["Part-Fingerprint"] == fingerprintOf(body))
        uploads.getValue(path[2]).parts[path.last().toInt()] = body
        return json("""{ "number": ${path.last()} }""")
    }

    private fun MockRequestHandleScope.show(path: List<String>): HttpResponseData {
        val upload =
            uploads[path[2]]
                ?: return json("""{ "errors": [{ "code": "uploads.unknown" }] }""", HttpStatusCode.NotFound)
        if (path.size == 3) return json(describe(upload))
        return respond(HIDDEN, headers = headersOf(HttpHeaders.ContentType, "image/webp"))
    }

    private fun finish(id: String): String {
        val upload = uploads.getValue(id)
        val print =
            fingerprintOfParts(
                upload.parts.entries
                    .sortedBy { it.key }
                    .map { fingerprintOf(it.value) },
            )
        check(
            upload.plan
                .getValue("fingerprint")
                .jsonPrimitive.content == print,
        )
        upload.state = stateAfter
        return describe(upload)
    }

    private fun describe(upload: Kept): String {
        val bytes =
            upload.plan
                .getValue("bytes")
                .jsonPrimitive.int
        val partBytes =
            upload.plan
                .getValue("partBytes")
                .jsonPrimitive.int
        return """{ "state": "${upload.state}", "parts": ${(bytes + partBytes - 1) / partBytes},
            "kept": ${upload.parts.keys.sorted()}, "refusal": ${refusal?.let { "\"$it\"" }} }"""
    }

    companion object {
        const val HIDDEN = "hidden faces"
    }
}
