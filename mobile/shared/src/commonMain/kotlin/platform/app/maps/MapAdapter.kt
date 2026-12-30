package platform.app.maps

import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.ImageBitmap
import kotlinx.serialization.Serializable

data class MapPoint(
    val id: String,
    val latitude: Double,
    val longitude: Double,
    val title: String,
    val type: String = "",
)

@Serializable
data class MapPlace(
    val latitude: Double,
    val longitude: Double,
    val zoom: Double,
)

data class MapSetUp(
    val place: MapPlace,
    val points: List<MapPoint>,
    val showsPerson: Boolean,
    val isDark: Boolean,
    val follows: Boolean = false,
    val signs: Map<String, ImageBitmap> = emptyMap(),
)

interface MapAdapter {
    fun findProblem(): String?

    @Composable
    fun Show(
        setUp: MapSetUp,
        onMove: (MapPlace) -> Unit,
        modifier: Modifier,
    )
}

const val TEST_MAP = "test"
