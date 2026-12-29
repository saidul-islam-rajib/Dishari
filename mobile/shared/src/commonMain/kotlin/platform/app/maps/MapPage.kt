package platform.app.maps

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.luminance
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import platform.app.Device
import platform.app.agreements.LOCATION
import platform.app.files.tolerantJson
import platform.app.location.Access
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts

private const val DARK_BELOW = 0.5f

@Composable
fun MapPage(
    device: Device,
    settings: SettingValues,
    points: List<MapPoint>,
) {
    val texts = LocalTexts.current
    val name = settings.text("maps.provider")
    var tries by rememberSaveable { mutableStateOf(0) }
    val chosen = device.maps[name]
    val problem = remember(name, tries) { if (chosen == null) "app.map_unknown" else chosen.findProblem() }
    val adapter = if (chosen == null || problem != null) TestMap else chosen
    var moved by rememberSaveable { mutableStateOf<String?>(null) }
    val given by device.answers.given.collectAsState()
    val access by device.location.state.collectAsState()

    Column(Modifier.fillMaxSize()) {
        if (problem != null) {
            Column(Modifier.padding(horizontal = 24.dp, vertical = 8.dp)) {
                Text(texts.write(problem), Modifier.semantics { liveRegion = LiveRegionMode.Polite })
                OutlinedButton({ tries++ }) { Text(texts.write("app.try_again")) }
            }
        }

        key(adapter) {
            adapter.Show(
                MapSetUp(
                    place = moved?.let { tolerantJson.decodeFromString<MapPlace>(it) } ?: settings.readStart(),
                    points = points,
                    showsPerson = given.isAccepted(LOCATION) && access in listOf(Access.Exact, Access.Rough),
                    isDark = MaterialTheme.colorScheme.background.luminance() < DARK_BELOW,
                ),
                { moved = tolerantJson.encodeToString(it) },
                Modifier.weight(1f).semantics { contentDescription = texts.write("app.map") },
            )
        }
    }
}

private fun SettingValues.readStart() =
    MapPlace(number("maps.start_latitude"), number("maps.start_longitude"), number("maps.start_zoom"))
