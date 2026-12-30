package platform.app.maps

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import platform.app.Device
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Tone
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts

class MapChoice(
    val adapter: MapAdapter,
    val problem: String?,
    val tryAgain: () -> Unit,
)

@Composable
fun chooseMap(
    device: Device,
    settings: SettingValues,
): MapChoice {
    val name = settings.text("maps.provider")
    var tries by rememberSaveable { mutableStateOf(0) }
    val chosen = device.maps[name]
    val problem = remember(name, tries) { if (chosen == null) "app.map_unknown" else chosen.findProblem() }
    val adapter = if (chosen == null || problem != null) TestMap else chosen
    return MapChoice(adapter, problem) { tries++ }
}

@Composable
fun MapProblem(
    choice: MapChoice,
    modifier: Modifier = Modifier,
) {
    val texts = LocalTexts.current

    choice.problem?.let {
        Notice(texts.write(it), modifier, Tone.Warn, "map") {
            ActionButton(texts.write("app.try_again"), choice.tryAgain, kind = ButtonKind.Quiet)
        }
    }
}

fun SettingValues.readStart() =
    MapPlace(number("maps.start_latitude"), number("maps.start_longitude"), number("maps.start_zoom"))
