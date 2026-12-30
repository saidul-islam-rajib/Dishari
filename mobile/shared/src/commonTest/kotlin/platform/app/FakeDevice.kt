package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.performClick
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
import kotlinx.io.files.Path
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.accident.NoShareSheet
import platform.app.accident.ShareSheet
import platform.app.account.NoPhoneLock
import platform.app.account.PhoneLock
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.Answers
import platform.app.agreements.LOCATION
import platform.app.collecting.FilmCamera
import platform.app.collecting.MotionSource
import platform.app.collecting.NoFilmCamera
import platform.app.collecting.NoMotion
import platform.app.collecting.RideShelf
import platform.app.connection.AppDetails
import platform.app.connection.NetworkWatch
import platform.app.connection.PhoneSystem
import platform.app.connection.Server
import platform.app.connection.SteadyNetwork
import platform.app.emergency.NoSms
import platform.app.emergency.NoVolumeKeys
import platform.app.emergency.PhoneSms
import platform.app.emergency.VolumeKeys
import platform.app.files.AppFiles
import platform.app.files.BuiltInFiles
import platform.app.files.tolerantJson
import platform.app.location.LocationAccess
import platform.app.maps.MapAdapter
import platform.app.reporting.Camera
import platform.app.reporting.LaterSending
import platform.app.reporting.NoCamera
import platform.app.reporting.NoLaterSending
import platform.app.reporting.ShotFolder
import platform.app.riding.CalmPhone
import platform.app.riding.Elapsed
import platform.app.riding.LocationSource
import platform.app.riding.NoBackground
import platform.app.riding.NoLocations
import platform.app.riding.PhoneState
import platform.app.riding.RIDE_COUNTS
import platform.app.riding.RideBackground
import platform.app.riding.SUDDEN_MOVES
import platform.app.settings.SettingValues
import platform.app.signals.NoVibration
import platform.app.signals.NoVoice
import platform.app.signals.Vibration
import platform.app.signals.Voice
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import platform.app.support.PhonePart
import platform.app.support.Update
import kotlin.time.TimeSource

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

val sampleApp = AppDetails("1.2.3", "https://server.example", 20, 10, 180)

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
    background: RideBackground = NoBackground,
    voice: Voice = NoVoice,
    vibration: Vibration = NoVibration,
    phone: PhoneState = CalmPhone,
    askForNotices: () -> Unit = {},
    locations: LocationSource = NoLocations,
    elapsed: Elapsed = Elapsed(TimeSource.Monotonic.markNow()::elapsedNow),
    camera: Camera = NoCamera,
    shots: ShotFolder = ShotFolder(Path("reports")),
    network: NetworkWatch = SteadyNetwork,
    laterSending: LaterSending = NoLaterSending,
    filmCamera: FilmCamera = NoFilmCamera,
    motion: MotionSource = NoMotion,
    volumeKeys: VolumeKeys = NoVolumeKeys,
    shelf: RideShelf = RideShelf(Path("rides")),
    accidents: ShotFolder = ShotFolder(Path("accidents")),
    ownData: ShotFolder = ShotFolder(Path(SystemTemporaryDirectory, "own-data")),
    share: ShareSheet = NoShareSheet,
    sms: PhoneSms = NoSms,
    lock: PhoneLock = NoPhoneLock,
    answer: Answer = { json("{}") },
): Device {
    if (!isNew) {
        listOf("limits", "privacy", LOCATION, RIDE_COUNTS, SUDDEN_MOVES).forEach {
            Answers(storage).give(
                Agreement(it, AgreementKind.Notice, 1),
                it !in listOf(LOCATION, RIDE_COUNTS, SUDDEN_MOVES),
                "en",
            )
        }
    }

    return Device(
        system = PhoneSystem.Android,
        engine = createEngine(answer),
        storage = storage,
        safeStorage = safeStorage,
        mapStorage = mapStorage,
        random = { ByteArray(it) { 7 } },
        location = location,
        background = background,
        voice = voice,
        vibration = vibration,
        phone = phone,
        askForNotices = askForNotices,
        locations = locations,
        elapsed = elapsed,
        maps = maps,
        missingParts = missing,
        camera = camera,
        shots = shots,
        network = network,
        accidents = accidents,
        ownData = ownData,
        share = share,
        sms = sms,
        lock = lock,
        laterSending = laterSending,
        filmCamera = filmCamera,
        motion = motion,
        volumeKeys = volumeKeys,
        shelf = shelf,
        files = files,
    )
}

@OptIn(ExperimentalTestApi::class)
fun ComposeUiTest.openSettings() {
    onNode(hasText("Settings") and hasClickAction()).performClick()
    waitForIdle()
}

fun builtInSettings(changes: Map<String, String> = emptyMap()): SettingValues {
    var values = emptyMap<String, String>()
    runTest { values = tolerantJson.decodeFromString(BuiltInFiles.read("settings.json")) }
    return SettingValues(values, changes)
}
