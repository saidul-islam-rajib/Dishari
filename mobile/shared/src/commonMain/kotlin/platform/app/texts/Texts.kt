package platform.app.texts

import androidx.compose.runtime.staticCompositionLocalOf
import platform.app.files.AppFiles
import platform.app.files.readBranding
import platform.app.files.tolerantJson

class Texts(
    private val chosen: Map<String, String>,
    private val fallback: Map<String, String>,
    private val always: Map<String, String> = emptyMap(),
) {
    fun write(
        key: String,
        values: Map<String, Any?> = emptyMap(),
    ): String {
        val text = chosen[key] ?: fallback[key] ?: key
        return place.replace(text) { found ->
            val name = found.groupValues[1]
            (values[name] ?: always[name])?.toString() ?: found.value
        }
    }

    fun knows(key: String): Boolean = key in fallback

    private companion object {
        val place = Regex("\\{(\\w+)\\}")
    }
}

const val DEFAULT_LANGUAGE = "en"

suspend fun AppFiles.listLanguages(): List<String> = tolerantJson.decodeFromString(read("languages.json"))

fun chooseLanguage(
    wanted: List<String?>,
    known: List<String>,
): String = wanted.firstOrNull { it in known } ?: DEFAULT_LANGUAGE

const val OWN_NAME = "language.name"

suspend fun AppFiles.nameLanguages(): Map<String, String> =
    listLanguages().associateWith { readLanguage(it)[OWN_NAME] ?: it }

suspend fun AppFiles.readTexts(language: String = DEFAULT_LANGUAGE): Texts =
    Texts(
        chosen = readLanguage(language),
        fallback = readLanguage(DEFAULT_LANGUAGE),
        always = mapOf("name" to readBranding().name),
    )

private suspend fun AppFiles.readLanguage(language: String): Map<String, String> =
    tolerantJson.decodeFromString(read("languages/$language.json"))

val LocalTexts = staticCompositionLocalOf { Texts(emptyMap(), emptyMap()) }
