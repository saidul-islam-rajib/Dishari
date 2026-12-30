package platform.app.texts

import kotlinx.datetime.LocalDate
import kotlinx.datetime.LocalTime
import kotlinx.datetime.TimeZone
import kotlinx.datetime.TimeZoneContext
import kotlinx.datetime.format.char
import kotlinx.datetime.number
import kotlinx.datetime.toLocalDateTime
import kotlin.time.Instant

private val CLOCK_FORM =
    LocalTime.Format {
        hour()
        char(':')
        minute()
    }

fun clockOf(
    at: Instant,
    zone: TimeZone = TimeZoneContext.System.currentTimeZone(),
): String = CLOCK_FORM.format(at.toLocalDateTime(zone).time)

fun clockOfHour(hour: Int): String = CLOCK_FORM.format(LocalTime(hour % HOURS_A_DAY, 0))

fun Texts.day(date: LocalDate): String =
    write(
        "app.whole_day",
        mapOf("day" to date.day, "month" to write("month.${date.month.number}"), "year" to date.year),
    )

fun Texts.moment(
    at: Instant,
    zone: TimeZone = TimeZoneContext.System.currentTimeZone(),
): String {
    val date = at.toLocalDateTime(zone).date
    return write(
        "app.moment",
        mapOf("day" to date.day, "month" to write("month.${date.month.number}"), "clock" to clockOf(at, zone)),
    )
}

private const val HOURS_A_DAY = 24
