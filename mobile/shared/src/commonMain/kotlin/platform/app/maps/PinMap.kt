package platform.app.maps

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import platform.app.Device
import platform.app.holemap.Place
import platform.app.looks.Looks
import platform.app.looks.Symbol
import platform.app.looks.parts.rounded
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts

private const val CLOSE_ZOOM = 18.0
private const val HAND_METRES = 2.0
private const val MAP_SHAPE = 1.6f

@Composable
fun PinMap(
    device: Device,
    settings: SettingValues,
    start: Place,
    showsPerson: Boolean,
    isMoved: Boolean,
    onMove: (Place?) -> Unit,
) {
    val texts = LocalTexts.current
    val choice = chooseMap(device, settings)
    var seen by remember { mutableStateOf(MapPlace(start.latitude, start.longitude, CLOSE_ZOOM)) }

    MapProblem(choice)
    Box(
        Modifier.fillMaxWidth().aspectRatio(MAP_SHAPE).rounded(),
        contentAlignment = Alignment.Center,
    ) {
        key(choice.adapter) {
            choice.adapter.Show(
                MapSetUp(
                    place = seen,
                    points = emptyList(),
                    showsPerson = showsPerson,
                    isDark = Looks.isDark,
                ),
                {
                    seen = it
                    val place = Place(it.latitude, it.longitude)
                    onMove(place.takeIf { isMoved || place.metresTo(start) > HAND_METRES })
                },
                Modifier.fillMaxSize().semantics { contentDescription = texts.write("app.map") },
            )
        }
        Symbol(
            "map-pin",
            Modifier.padding(bottom = Looks.spaces.huge),
            color = Looks.colors.info,
            size = Looks.spaces.huge,
        )
    }
}
