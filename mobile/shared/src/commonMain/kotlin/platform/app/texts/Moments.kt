package platform.app.texts

import kotlinx.datetime.LocalDate
import kotlinx.datetime.LocalTime
import kotlinx.datetime.TimeZone
import kotlinx.datetime.TimeZoneContext
import kotlinx.datetime.format.Padding
import kotlinx.datetime.format.char
import kotlinx.datetime.number
import kotlinx.datetime.toLocalDateTime
import kotlin.time.Instant

private const val HOURS_A_DAY = 24
private const val HALF_A_DAY = 12

private val CLOCK_FORM =
    LocalTime.Format {
        amPmHour(Padding.NONE)
        char(':')
        minute()
    }

fun Texts.clock(time: LocalTime): String =
    write(if (time.hour < HALF_A_DAY) "clock.am" else "clock.pm", mapOf("clock" to CLOCK_FORM.format(time)))

fun Texts.clock(
    at: Instant,
    zone: TimeZone = TimeZoneContext.System.currentTimeZone(),
): String = clock(at.toLocalDateTime(zone).time)

fun Texts.clockOfHour(hour: Int): String = clock(LocalTime(hour % HOURS_A_DAY, 0))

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
        mapOf("day" to date.day, "month" to write("month.${date.month.number}"), "clock" to clock(at, zone)),
    )
}
