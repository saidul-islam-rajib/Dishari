package platform.app

import io.ktor.client.engine.mock.MockEngine
import io.ktor.client.engine.mock.MockRequestHandleScope
import io.ktor.client.engine.mock.respond
import io.ktor.client.request.HttpRequestData
import io.ktor.client.request.HttpResponseData
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.http.headersOf
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.test.runTest
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.Answers
import platform.app.agreements.LOCATION
import platform.app.connection.AppDetails
import platform.app.connection.PhoneSystem
import platform.app.connection.Server
import platform.app.files.AppFiles
import platform.app.files.BuiltInFiles
import platform.app.files.tolerantJson
import platform.app.location.LocationAccess
import platform.app.maps.MapAdapter
import platform.app.settings.SettingValues
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import platform.app.support.PhonePart
import platform.app.support.Update

typealias Answer = suspend MockRequestHandleScope.(HttpRequestData) -> HttpResponseData

fun MockRequestHandleScope.json(
    text: String,
    status: HttpStatusCode = HttpStatusCode.OK,
    tag: String? = null,
): HttpResponseData =
    respond(
        text,
        status,
        headersOf(
            *listOfNotNull(
                HttpHeaders.ContentType to listOf("application/json"),
                tag?.let { HttpHeaders.ETag to listOf(it) },
            ).toTypedArray(),
        ),
    )

val sampleApp = AppDetails("1.2.3", "https://server.example", 20, 10)

private fun createEngine(answer: Answer) =
    MockEngine.create {
        dispatcher = Dispatchers.Unconfined
        addHandler(answer)
    }

fun fakeServer(
    app: AppDetails = sampleApp,
    update: Update = Update(MemoryStorage(), app.version),
    answer: Answer,
) = Server(createEngine(answer), app, PhoneSystem.Android, update)

fun fakeDevice(
    storage: Storage = MemoryStorage(),
    safeStorage: Storage = MemoryStorage(),
    mapStorage: Storage = MemoryStorage(),
    files: AppFiles = BuiltInFiles,
    location: LocationAccess = FakeLocation(),
    maps: Map<String, MapAdapter> = emptyMap(),
    missing: Set<PhonePart> = emptySet(),
    isNew: Boolean = false,
    answer: Answer = { json("{}") },
): Device {
    if (!isNew) {
        listOf("limits", "privacy", LOCATION).forEach {
            Answers(storage).give(Agreement(it, AgreementKind.Notice, 1), it != LOCATION, "en")
        }
    }

    return Device(
        PhoneSystem.Android,
        createEngine(answer),
        storage,
        safeStorage,
        mapStorage,
        { ByteArray(it) { 7 } },
        location,
        maps,
        missing,
        files,
    )
}

fun builtInSettings(changes: Map<String, String> = emptyMap()): SettingValues {
    var values = emptyMap<String, String>()
    runTest { values = tolerantJson.decodeFromString(BuiltInFiles.read("settings.json")) }
    return SettingValues(values, changes)
}
