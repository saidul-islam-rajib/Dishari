package platform.app

import io.ktor.client.engine.mock.MockRequestHandleScope
import io.ktor.client.engine.mock.toByteArray
import io.ktor.client.request.HttpRequestData
import io.ktor.client.request.HttpResponseData
import io.ktor.http.HttpMethod
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.datetime.LocalDate
import kotlinx.io.IOException

class FakeIdentity {
    val sent = mutableListOf<Pair<String, String>>()
    val refusals = mutableMapOf<String, ArrayDeque<String>>()
    var isOnline = true
    var account = "a1"
    var rider = "null"
    var person = """{ "name": null, "isChecked": false, "nationalId": null }"""
    var work = "null"
    var afterSend: () -> Unit = {}
    var lessonResult = """{ "isPassed": true, "right": 2, "rightNeeded": 2, "wrong": [] }"""

    val answer: Answer = { reply(it) }

    fun find(path: String): List<String> = sent.filter { it.first == path }.map { it.second }

    fun refuse(
        path: String,
        vararg codes: String,
    ) = codes.forEach { refusals.getOrPut(path, ::ArrayDeque).add(it) }

    private suspend fun MockRequestHandleScope.reply(request: HttpRequestData): HttpResponseData {
        val path = request.url.encodedPath.removePrefix("/api/")
        if (!isOnline) throw IOException("no internet")

        if (request.method != HttpMethod.Get) {
            sent += path.replace(Regex("pictures/.*"), "pictures") to request.body.toByteArray().decodeToString()
            val place = if ("/pictures/" in path) "identity/pictures" else path
            refusals[place]?.removeFirstOrNull()?.let { return refuseWith(it) }
            if (path == "identity/rider" && rider == "null") rider = riderWith()
            afterSend()
        }

        return when {
            path == "accounts/connect/token" -> {
                json("""{ "access_token": "a", "refresh_token": "r" }""")
            }

            path == "accounts/account" -> {
                json("""{ "id": "$account", "number": "+8801700000000", "name": "Jamal" }""")
            }

            path == "accounts/account/age" -> {
                json("""{ "stated": true }""")
            }

            path == "identity/join" -> {
                json(JOIN)
            }

            path == "identity/rider" && request.method == HttpMethod.Get -> {
                json("""{ "rider": $rider }""")
            }

            path == "identity/rider/work-photo" -> {
                json("""{ "photo": $work }""")
            }

            path == "identity/rider/lesson" -> {
                json(if (request.method == HttpMethod.Get) LESSON else lessonResult)
            }

            path.startsWith("identity/person") -> {
                json(person)
            }

            "/pictures/" in path -> {
                json("""{ "id": "p" }""")
            }

            path.startsWith("identity/") -> {
                json(rider)
            }

            path == "support/alerts" -> {
                json("""{ "messages": [] }""")
            }

            path.startsWith("support/") || path.startsWith("accounts/account/") -> {
                json("[]")
            }

            else -> {
                json("{}")
            }
        }
    }

    private fun MockRequestHandleScope.refuseWith(code: String) =
        json("""{ "errors": [{ "code": "$code" }] }""", HttpStatusCode.Conflict)
}

const val BIKE = """{ "id": "v1", "kind": "Motorbike", "brand": "Yamaha", "model": "FZS", "color": "Black",
    "year": 2022, "plate": "LA 21-4587", "isOwn": true, "isInUse": true }"""

const val OTHER_BIKE = """{ "id": "v2", "kind": "Scooter", "brand": "Vespa", "model": "S", "color": "Red",
    "year": 2020, "plate": "LA 33-1111", "isOwn": false, "isInUse": false }"""

fun step(
    paper: String,
    state: String,
    extra: String = "",
) = """{ "paper": "$paper", "state": "$state" $extra }"""

fun riderWith(
    state: String = "Open",
    vehicles: List<String> = emptyList(),
    steps: List<String> = emptyList(),
    papers: String = "",
    hasPassedLesson: Boolean = false,
    extra: String = "",
) = """{ "city": "Dhaka", "name": "Jamal Uddin", "state": "$state", "hasPassedLesson": $hasPassedLesson,
    "vehicles": $vehicles, "papers": [$papers], "steps": $steps $extra }"""

fun workPhoto(
    state: String,
    goodUntil: LocalDate,
    sendFrom: LocalDate,
    hasAgreed: Boolean = false,
    extra: String = "",
) = """{ "state": "$state", "goodUntil": "$goodUntil", "sendFrom": "$sendFrom", "needsHelmet": true,
    "hasAgreed": $hasAgreed $extra }"""

private const val JOIN = """{ "cities": ["Dhaka", "Sylhet"], "proof": "national_id", "papers": [
    { "key": "face", "of": "Person", "pictures": ["Front"],
      "texts": { "en": { "name": "Photo of your face", "help": "No helmet." } } },
    { "key": "national_id", "of": "Person", "pictures": ["Front", "Back"], "number": "^[0-9]{10}$",
      "texts": { "en": { "name": "National ID", "help": "Both sides." } } },
    { "key": "tax_token", "of": "Vehicle", "pictures": ["Front"], "hasLastDay": true,
      "texts": { "en": { "name": "Tax token", "help": "The newest one." } } } ],
    "vehicles": [{ "vehicle": "Motorbike", "seats": 1 }, { "vehicle": "Car", "seats": 4 }],
    "refusals": [{ "key": "unclear", "needsNote": false, "texts": { "en": "Hard to read." } }],
    "workPhotoRefusals": [{ "key": "no_helmet", "needsNote": false, "texts": { "en": "No helmet in sight." } }] }"""

private const val LESSON = """{ "pages": [
    { "key": "helmet", "icon": "hard-hat", "texts": { "en": { "title": "Two helmets", "body": "Close both." } } } ],
    "questions": [
    { "key": "first", "texts": { "en": { "question": "Who wears a helmet?", "answers": ["Nobody", "Both"] } } },
    { "key": "second", "texts": { "en": { "question": "When do you read?", "answers": ["Stopped", "Riding"] } } } ],
    "rightNeeded": 2 }"""
