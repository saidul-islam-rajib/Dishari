package platform.app.looks.parts

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.KeyboardType
import platform.app.looks.Looks
import platform.app.shared.TypedDay
import platform.app.texts.LocalTexts

private const val SHORT = 2

@Composable
fun DayEntry(
    value: TypedDay,
    onChange: (TypedDay) -> Unit,
) = Row(horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
    Digits("app.day", value.day, SHORT) { onChange(value.copy(day = it)) }
    Digits("app.month", value.month, SHORT) { onChange(value.copy(month = it)) }
    Digits("app.year", value.year, TypedDay.YEAR_DIGITS) { onChange(value.copy(year = it)) }
}

@Composable
private fun RowScope.Digits(
    label: String,
    value: String,
    longest: Int,
    onChange: (String) -> Unit,
) = Entry(
    LocalTexts.current.write(label),
    value,
    Modifier.weight(longest.toFloat()),
    KeyboardType.Number,
) { onChange(it.filter(Char::isDigit).take(longest)) }
