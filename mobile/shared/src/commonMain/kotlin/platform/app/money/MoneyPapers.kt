package platform.app.money

import kotlinx.io.files.Path
import platform.app.accident.ShareSheet
import platform.app.files.AppFiles
import platform.app.reporting.ShotFolder

private const val FORM = "money-paper.html"
private const val PAPER_TYPE = "text/html"

data class PaperLine(
    val name: String,
    val value: String,
    val isSum: Boolean = false,
)

data class MoneyPaper(
    val file: String,
    val title: String,
    val about: List<String>,
    val lines: List<PaperLine>,
)

class MoneyPapers(
    private val folder: ShotFolder,
    private val files: AppFiles,
) {
    suspend fun share(
        paper: MoneyPaper,
        sheet: ShareSheet,
    ): Boolean = sheet.open(paper.title, paper.title, listOf(write(paper)), PAPER_TYPE)

    private suspend fun write(paper: MoneyPaper): Path {
        val name = "${paper.file}.html"
        val lines =
            paper.lines.joinToString("\n") {
                val sum = if (it.isSum) " class=\"sum\"" else ""
                "<tr$sum><th scope=\"row\">${it.name.escape()}</th><td>${it.value.escape()}</td></tr>"
            }
        val parts =
            mapOf(
                "title" to paper.title.escape(),
                "about" to paper.about.joinToString("\n") { "<p>${it.escape()}</p>" },
                "lines" to lines,
            )

        folder.write(name, place.replace(files.read(FORM)) { parts.getValue(it.groupValues[1]) }.encodeToByteArray())
        return folder.find(name)
    }

    private companion object {
        val place = Regex("\\{\\{(\\w+)\\}\\}")
        val signs = mapOf('&' to "&amp;", '<' to "&lt;", '>' to "&gt;", '"' to "&quot;", '\'' to "&#39;")

        fun String.escape() = map { signs[it] ?: it.toString() }.joinToString("")
    }
}
