package platform.app

import io.ktor.client.engine.HttpClientEngine
import platform.app.account.AnswerSender
import platform.app.account.Session
import platform.app.account.SignUp
import platform.app.agreements.Agreement
import platform.app.agreements.Agreements
import platform.app.agreements.Answers
import platform.app.agreements.LOCATION
import platform.app.agreements.readAgreements
import platform.app.connection.AppDetails
import platform.app.connection.Install
import platform.app.connection.PhoneSystem
import platform.app.connection.RandomBytes
import platform.app.connection.Server
import platform.app.connection.readApp
import platform.app.files.AppFiles
import platform.app.files.BuiltInFiles
import platform.app.files.tolerantJson
import platform.app.holemap.HoleMap
import platform.app.location.Access
import platform.app.location.LocationAccess
import platform.app.looks.Theme
import platform.app.looks.readTheme
import platform.app.maps.MapAdapter
import platform.app.maps.TEST_MAP
import platform.app.maps.TestMap
import platform.app.riding.Elapsed
import platform.app.riding.RideKeeper
import platform.app.settings.PreferenceStore
import platform.app.settings.RemoteSettings
import platform.app.settings.SavedPreferences
import platform.app.storage.Storage
import platform.app.support.PhonePart
import platform.app.support.PhoneParts
import platform.app.support.Update
import platform.app.texts.nameLanguages
import kotlin.time.TimeSource

class Device(
    val system: PhoneSystem,
    val engine: HttpClientEngine,
    val storage: Storage,
    val safeStorage: Storage,
    val mapStorage: Storage,
    val random: RandomBytes,
    val location: LocationAccess,
    maps: Map<String, MapAdapter> = emptyMap(),
    missingParts: Set<PhonePart> = emptySet(),
    val files: AppFiles = BuiltInFiles,
    val elapsed: Elapsed = Elapsed(TimeSource.Monotonic.markNow()::elapsedNow),
) {
    val preferences: PreferenceStore = SavedPreferences(storage)
    val answers = Answers(storage)
    val parts = PhoneParts(storage, missingParts)
    val maps = maps + (TEST_MAP to TestMap)
}

class Parts(
    val app: AppDetails,
    val theme: Theme,
    val languages: Map<String, String>,
    val server: Server,
    val install: Install,
    val settings: RemoteSettings,
    val holeMap: HoleMap,
    val rides: RideKeeper,
    val agreements: Agreements,
    val session: Session,
    val signUp: SignUp,
    val answerSender: AnswerSender,
    val update: Update,
)

suspend fun Device.createParts(): Parts {
    val app = files.readApp()
    val update = Update(storage, app.version)
    val server = Server(engine, app, system, update)

    val install = Install(safeStorage, random, server, app, system)
    val session = Session(safeStorage, server)

    val settings =
        RemoteSettings(
            server,
            storage,
            tolerantJson.decodeFromString(files.read("settings.json")),
            app.retrySeconds,
        )

    val holeMap = HoleMap(server, mapStorage, settings.values, app.retrySeconds)

    return Parts(
        app = app,
        theme = files.readTheme(),
        languages = files.nameLanguages(),
        server = server,
        install = install,
        settings = settings,
        holeMap = holeMap,
        rides = RideKeeper(settings.values, holeMap.copy, storage, elapsed),
        agreements = files.readAgreements(),
        session = session,
        signUp = SignUp(safeStorage, server, install, session, answers),
        answerSender = AnswerSender(answers, session, app::retrySeconds),
        update = update,
    )
}

fun Device.answer(
    agreement: Agreement,
    accepted: Boolean,
    language: String,
) {
    answers.give(agreement, accepted, language)

    if (accepted && agreement.key == LOCATION && location.state.value == Access.NotAsked) {
        location.ask()
    }
}
