package platform.app

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.v2.runComposeUiTest
import org.robolectric.RuntimeEnvironment
import platform.app.maps.GoogleMapAdapter
import platform.app.maps.MapPlace
import platform.app.maps.MapSetUp
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull

@OptIn(ExperimentalTestApi::class)
class GoogleMapTest : ScreenTest() {
    private val context = RuntimeEnvironment.getApplication()

    @Test
    fun a_missing_key_or_missing_google_services_are_found() {
        assertEquals("app.map_no_key", GoogleMapAdapter(context).findProblem())
        assertEquals("app.map_no_google", GoogleMapAdapter(context, "key").findProblem())
        assertNull(GoogleMapAdapter(context, "key") { true }.findProblem())
    }

    @Test
    fun the_map_opens_and_closes_without_google_services() =
        runComposeUiTest {
            var isShown by mutableStateOf(true)
            val setUp = MapSetUp(MapPlace(23.8, 90.4, 12.0), emptyList(), showsPerson = false, isDark = false)
            setContent { if (isShown) GoogleMapAdapter(context, "key").Show(setUp, {}, Modifier) }
            waitForIdle()
            isShown = false
            waitForIdle()
        }
}
