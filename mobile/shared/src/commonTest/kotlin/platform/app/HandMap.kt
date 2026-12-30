package platform.app

import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import platform.app.maps.MapAdapter
import platform.app.maps.MapPlace
import platform.app.maps.MapSetUp

internal class HandMap : MapAdapter {
    var shown: MapSetUp? = null
    var move: (MapPlace) -> Unit = {}

    override fun findProblem(): String? = null

    @Composable
    override fun Show(
        setUp: MapSetUp,
        onMove: (MapPlace) -> Unit,
        modifier: Modifier,
    ) {
        shown = setUp
        move = onMove
    }
}
