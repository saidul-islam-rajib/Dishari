package platform.app.accident

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalUriHandler
import kotlinx.datetime.DateTimeUnit
import kotlinx.datetime.LocalDate
import kotlinx.datetime.TimeZone
import kotlinx.datetime.TimeZoneContext
import kotlinx.datetime.plus
import kotlinx.datetime.toLocalDateTime
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.Notice
import platform.app.settings.SettingValues
import platform.app.support.tryOpen
import platform.app.texts.LocalTexts
import platform.app.texts.day
import kotlin.time.Clock
import kotlin.time.Instant

fun Instant.toDay(zone: TimeZone = TimeZoneContext.System.currentTimeZone()): LocalDate = toLocalDateTime(zone).date

fun SettingValues.lastDayForAid(accident: LocalDate): LocalDate =
    accident.plus(wholeNumber("aid.days"), DateTimeUnit.DAY)

fun List<AccidentReport>.findAidReminder(
    settings: SettingValues,
    today: LocalDate,
): AccidentReport? {
    val latest = today.plus(settings.wholeNumber("aid.remind_days"), DateTimeUnit.DAY)
    return filter { it.remindsOfAid && settings.lastDayForAid(it.day) in today..latest }.minByOrNull { it.day }
}

@Composable
fun AidGroup(
    report: AccidentReport,
    settings: SettingValues,
) {
    val texts = LocalTexts.current
    val last = settings.lastDayForAid(report.day)
    val hasPassed = last < Clock.System.now().toDay()

    Group(texts.write("app.aid")) {
        Help(texts.write(if (hasPassed) "app.aid_passed" else "app.aid_help", mapOf("day" to texts.day(last))))
        AidButton(settings)
    }
}

@Composable
fun AidReminder(
    book: AccidentBook,
    settings: SettingValues,
) {
    val texts = LocalTexts.current
    val reports by book.reports.collectAsState(emptyList())
    val report = reports.findAidReminder(settings, Clock.System.now().toDay()) ?: return

    Notice(
        texts.write("app.aid_remind", mapOf("day" to texts.day(settings.lastDayForAid(report.day)))),
        icon = "file-text",
    ) {
        AidButton(settings)
        ActionButton(texts.write("app.aid_close"), { book.closeReminder(report) }, kind = ButtonKind.Plain)
    }
}

@Composable
private fun AidButton(settings: SettingValues) {
    val texts = LocalTexts.current
    val links = LocalUriHandler.current
    val link = settings.text("aid.link")

    if (link.isNotBlank()) {
        ActionButton(
            texts.write("app.aid_open"),
            { links.tryOpen(link) },
            Modifier.fillMaxWidth(),
            ButtonKind.Quiet,
            "file-text",
        )
    }
}
