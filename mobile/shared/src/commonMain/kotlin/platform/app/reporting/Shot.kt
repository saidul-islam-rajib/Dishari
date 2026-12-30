package platform.app.reporting

import platform.app.Device
import platform.app.settings.SettingValues
import kotlin.time.Duration.Companion.seconds

data class Shot(
    val name: String,
    val result: ShotResult,
)

suspend fun Device.takeShot(
    kind: ShotKind,
    settings: SettingValues,
    folder: ShotFolder = shots,
): Shot {
    val name = folder.reserve(kind)
    val taken = camera.take(kind, folder.find(name), settings.number("report.clip_seconds").seconds)
    val result = if (taken == ShotResult.Taken && !folder.has(name)) ShotResult.NotPossible else taken

    if (result != ShotResult.Taken) folder.delete(name)
    return Shot(name, result)
}
