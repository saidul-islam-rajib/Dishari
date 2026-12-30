package platform.app.settings

import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import platform.app.Device
import platform.app.Parts
import platform.app.agreements.LOCATION
import platform.app.answer
import platform.app.location.LocationChoice
import platform.app.looks.parts.SwitchRow
import platform.app.riding.RIDE_COUNTS
import platform.app.riding.SUDDEN_MOVES
import platform.app.texts.LocalTexts

private val SHARED = listOf(RIDE_COUNTS, SUDDEN_MOVES)

@Composable
fun SharedChoices(
    device: Device,
    parts: Parts,
    language: String,
) {
    LocationAnswer(device, parts, language)
    RideAnswers(device, parts, language)
}

@Composable
internal fun LocationAnswer(
    device: Device,
    parts: Parts,
    language: String,
) {
    val given by device.answers.given.collectAsState()

    parts.agreements.firstUse.firstOrNull { it.key == LOCATION }?.let { agreement ->
        LocationChoice(device.location, given.isAccepted(LOCATION)) { device.answer(agreement, it, language) }
    }
}

@Composable
internal fun RideAnswers(
    device: Device,
    parts: Parts,
    language: String,
) {
    val texts = LocalTexts.current
    val given by device.answers.given.collectAsState()

    parts.agreements.firstUse.filter { it.key in SHARED }.forEach { agreement ->
        SwitchRow(texts.write("app.shares.${agreement.key}"), given.isAccepted(agreement.key)) {
            device.answer(agreement, it, language)
        }
    }
}
