package platform.app.maps

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.ui.Modifier
import androidx.compose.ui.viewinterop.UIKitView
import platform.UIKit.UIView

interface MapWatcher {
    fun moved(place: MapPlace)
}

interface IosMap {
    val view: UIView

    fun show(setUp: MapSetUp)
}

interface IosMapMaker {
    val hasKey: Boolean

    fun create(
        place: MapPlace,
        watcher: MapWatcher,
    ): IosMap
}

class IosMapAdapter(
    private val maker: IosMapMaker,
) : MapAdapter {
    override fun findProblem(): String? = if (maker.hasKey) null else "app.map_no_key"

    @Composable
    override fun Show(
        setUp: MapSetUp,
        onMove: (MapPlace) -> Unit,
        modifier: Modifier,
    ) {
        val move by rememberUpdatedState(onMove)
        val map =
            remember {
                val watcher =
                    object : MapWatcher {
                        override fun moved(place: MapPlace) = move(place)
                    }
                maker.create(setUp.place, watcher)
            }
        UIKitView({ map.view }, modifier, update = { map.show(setUp) })
    }
}
