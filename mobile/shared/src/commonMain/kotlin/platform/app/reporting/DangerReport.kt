package platform.app.reporting

import kotlinx.serialization.Serializable
import platform.app.files.AppFiles
import platform.app.files.tolerantJson
import platform.app.holemap.DangerWords
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.texts.DEFAULT_LANGUAGE
import kotlin.time.Instant

@Serializable
data class ReportLimits(
    val mostFiles: Int,
    val leastAccuracyMetres: Int,
    val oldestDays: Int,
)

@Serializable
data class DangerReport(
    val id: String,
    val type: String,
    val place: Place,
    val accuracyMetres: Double? = null,
    val phoneMetres: Double? = null,
    val pretended: Boolean = false,
    val direction: Int? = null,
    val note: String? = null,
    val seenAt: Instant,
    val files: List<String> = emptyList(),
)

@Serializable
data class ReportType(
    val key: String,
    val placed: Boolean = true,
    val texts: Map<String, DangerWords>,
) {
    fun nameIn(language: String): String = (texts[language] ?: texts[DEFAULT_LANGUAGE])?.name ?: key
}

class ReportGuide(
    val limits: ReportLimits,
    private val builtIn: List<ReportType>,
) {
    fun nameOf(
        type: String,
        map: MapCopy,
        language: String,
    ): String =
        map.types[type]?.wordsIn(language)?.name
            ?: builtIn.firstOrNull { it.key == type }?.nameIn(language)
            ?: type

    fun typesOn(map: MapCopy): List<ReportType> =
        map.types.values
            .filter { it.on && it.placed }
            .map { ReportType(it.key, it.placed, it.texts) }
            .ifEmpty { builtIn.filter { it.placed } }
}

suspend fun AppFiles.readReportGuide() =
    ReportGuide(
        tolerantJson.decodeFromString(read("reports.json")),
        tolerantJson.decodeFromString(read("danger-types.json")),
    )
