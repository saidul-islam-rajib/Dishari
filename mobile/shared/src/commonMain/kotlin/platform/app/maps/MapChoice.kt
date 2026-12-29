package platform.app.maps

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import platform.app.Device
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
fun MapProblem(choice: MapChoice) {
    val texts = LocalTexts.current

    if (choice.problem != null) {
        Column(Modifier.padding(horizontal = 24.dp, vertical = 8.dp)) {
            Text(texts.write(choice.problem), Modifier.semantics { liveRegion = LiveRegionMode.Polite })
            OutlinedButton(choice.tryAgain) { Text(texts.write("app.try_again")) }
        }
    }
}

fun SettingValues.readStart() =
    MapPlace(number("maps.start_latitude"), number("maps.start_longitude"), number("maps.start_zoom"))
