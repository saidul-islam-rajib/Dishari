package platform.app.maps

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asSkiaBitmap
import androidx.compose.ui.viewinterop.UIKitView
import kotlinx.cinterop.BetaInteropApi
import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.addressOf
import kotlinx.cinterop.usePinned
import org.jetbrains.skia.Image
import platform.Foundation.NSData
import platform.Foundation.create
import platform.UIKit.UIImage
import platform.UIKit.UIScreen
import platform.UIKit.UIView

interface MapWatcher {
    fun moved(place: MapPlace)
}

interface IosMap {
    val view: UIView

    fun show(
        setUp: MapSetUp,
        signs: Map<String, UIImage>,
    )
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
        val signs = remember(setUp.signs) { setUp.signs.mapValues { (_, sign) -> sign.toPicture() } }
        UIKitView({ map.view }, modifier, update = { map.show(setUp, signs) })
    }
}

@OptIn(ExperimentalForeignApi::class, BetaInteropApi::class)
private fun ImageBitmap.toPicture(): UIImage {
    val bytes = checkNotNull(Image.makeFromBitmap(asSkiaBitmap()).encodeToData()).bytes
    val data = bytes.usePinned { NSData.create(bytes = it.addressOf(0), length = bytes.size.toULong()) }

    return UIImage(data = data, scale = UIScreen.mainScreen.scale)
}
