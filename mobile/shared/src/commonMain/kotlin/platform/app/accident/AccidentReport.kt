package platform.app.accident

import kotlinx.serialization.Serializable
import platform.app.connection.Problem
import platform.app.texts.Texts
import kotlin.time.Instant

@Serializable
data class AccidentPicture(
    val name: String,
    val hidden: String? = null,
    val problem: Problem? = null,
) {
    val isSettled: Boolean get() = hidden != null || problem != null
}

@Serializable
data class AccidentReport(
    val id: String,
    val madeAt: Instant,
    val time: String,
    val place: String = "",
    val roadProblem: String? = null,
    val words: String = "",
    val question: Long? = null,
    val pictures: List<AccidentPicture> = emptyList(),
    val owner: String? = null,
) {
    val isSettled: Boolean get() = pictures.all { it.isSettled }

    val files: List<String> get() = pictures.flatMap { listOfNotNull(it.name, it.hidden) }
}

fun Texts.write(
    report: AccidentReport,
    roadProblem: String?,
): String {
    val lines =
        listOf(
            "time" to report.time,
            "place" to report.place,
            "road" to roadProblem.orEmpty(),
            "words" to report.words,
            "question" to report.question?.toString().orEmpty(),
        ).filter { (_, value) -> value.isNotBlank() }
            .map { (part, value) -> write("app.accident_line.$part", mapOf("value" to value.trim())) }

    return (listOf(write("app.accident")) + lines + write("app.accident_made_with")).joinToString("\n")
}
