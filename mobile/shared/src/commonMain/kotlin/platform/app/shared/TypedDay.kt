package platform.app.shared

import androidx.compose.runtime.saveable.listSaver
import kotlinx.datetime.LocalDate
import kotlinx.datetime.number
import kotlinx.serialization.Serializable
import platform.app.connection.Problem
import platform.app.connection.ServerRefusal

@Serializable
data class TypedDay(
    val day: String = "",
    val month: String = "",
    val year: String = "",
) {
    val isFilled: Boolean get() = day.isNotEmpty() && month.isNotEmpty() && year.length == YEAR_DIGITS

    fun read(): LocalDate =
        try {
            LocalDate(year.toInt(), month.toInt(), day.toInt())
        } catch (_: IllegalArgumentException) {
            throw ServerRefusal(INVALID, listOf(Problem("app.wrong_day")))
        }

    companion object {
        const val YEAR_DIGITS = 4
        private const val INVALID = 400

        val Saver =
            listSaver({ listOf(it.day, it.month, it.year) }) { (day, month, year) -> TypedDay(day, month, year) }

        fun of(date: LocalDate) = TypedDay(date.day.toString(), date.month.number.toString(), date.year.toString())
    }
}
