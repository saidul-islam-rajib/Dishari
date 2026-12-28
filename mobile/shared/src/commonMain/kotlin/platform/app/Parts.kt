package platform.app

import io.ktor.client.engine.HttpClientEngine
import platform.app.connection.AppDetails
import platform.app.connection.Install
import platform.app.connection.PhoneSystem
import platform.app.connection.RandomBytes
import platform.app.connection.Server
import platform.app.connection.readApp
import platform.app.files.AppFiles
import platform.app.files.BuiltInFiles
import platform.app.files.tolerantJson
import platform.app.looks.Theme
import platform.app.looks.readTheme
import platform.app.settings.PreferenceStore
import platform.app.settings.RemoteSettings
import platform.app.settings.SavedPreferences
import platform.app.storage.Storage
import platform.app.texts.nameLanguages

class Device(
    val system: PhoneSystem,
    val engine: HttpClientEngine,
    val storage: Storage,
    val safeStorage: Storage,
    val random: RandomBytes,
    val files: AppFiles = BuiltInFiles,
) {
    val preferences: PreferenceStore = SavedPreferences(storage)
}

class Parts(
    val app: AppDetails,
    val theme: Theme,
    val languages: Map<String, String>,
    val server: Server,
    val install: Install,
    val settings: RemoteSettings,
)

suspend fun Device.createParts(): Parts {
    val app = files.readApp()
    val server = Server(engine, app, system)

    return Parts(
        app = app,
        theme = files.readTheme(),
        languages = files.nameLanguages(),
        server = server,
        install = Install(safeStorage, random, server, app, system),
        settings =
            RemoteSettings(
                server,
                storage,
                tolerantJson.decodeFromString(files.read("settings.json")),
                app.retrySeconds,
            ),
    )
}
