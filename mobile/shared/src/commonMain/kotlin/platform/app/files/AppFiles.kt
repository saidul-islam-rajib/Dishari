package platform.app.files

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import platform.app.resources.Res

fun interface AppFiles {
    suspend fun read(path: String): String
}

object BuiltInFiles : AppFiles {
    override suspend fun read(path: String): String = Res.readBytes("files/$path").decodeToString()
}

@Serializable
data class Branding(
    val name: String,
    val owner: String,
    val appId: String,
)

val tolerantJson =
    Json {
        ignoreUnknownKeys = true
        coerceInputValues = true
    }

suspend fun AppFiles.readBranding(): Branding = tolerantJson.decodeFromString(read("branding.json"))
