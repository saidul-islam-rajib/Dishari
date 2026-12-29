package platform.app

import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.pinch
import androidx.compose.ui.test.swipeLeft
import androidx.compose.ui.test.v2.runComposeUiTest
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.LOCATION
import platform.app.location.Access
import platform.app.maps.MapAdapter
import platform.app.maps.MapPlace
import platform.app.maps.MapPoint
import platform.app.maps.MapSetUp
import platform.app.maps.Mercator
import platform.app.maps.TestMap
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue

private class FakeMap(
    var problem: String? = null,
) : MapAdapter {
    var shown: MapSetUp? = null
    var move: (MapPlace) -> Unit = {}

    override fun findProblem(): String? = problem

    @Composable
    override fun Show(
        setUp: MapSetUp,
        onMove: (MapPlace) -> Unit,
        modifier: Modifier,
    ) {
        shown = setUp
        move = onMove
        Text("Real map", modifier)
    }
}

@OptIn(ExperimentalTestApi::class)
class MapTest : ScreenTest() {
    private val google = FakeMap()
    private val dhaka = MapPlace(23.8103, 90.4125, 12.0)

    private fun ComposeUiTest.openTab(name: String) = onNode(hasText(name) and hasClickAction()).performClick()

    private fun ComposeUiTest.open(
        location: FakeLocation = FakeLocation(),
        settings: String = "{}",
    ): Device {
        val device = fakeDevice(location = location, maps = mapOf("google" to google)) { json(settings) }
        setContent { App(device) }
        waitForIdle()
        return device
    }

    @Test
    fun google_comes_first_and_starts_at_the_set_place() =
        runComposeUiTest {
            open()
            onNodeWithText("Real map").assertIsDisplayed()
            assertEquals(dhaka, google.shown?.place)
        }

    @Test
    fun a_problem_shows_the_test_map_until_it_is_solved() =
        runComposeUiTest {
            google.problem = "app.map_no_google"
            open()
            onNodeWithText("This phone has no Google services, so you see a test map.").assertIsDisplayed()
            onNodeWithContentDescription("Map").assertIsDisplayed()

            google.problem = null
            onNodeWithText("Try again").performClick()
            onNodeWithText("Real map").assertIsDisplayed()
        }

    @Test
    fun the_setting_changes_the_map() =
        runComposeUiTest {
            open(settings = """{ "maps.provider": "test" }""")
            onNodeWithText("Real map").assertDoesNotExist()
            onNodeWithText("Try again").assertDoesNotExist()
            onNodeWithContentDescription("Map").assertIsDisplayed()
        }

    @Test
    fun a_map_from_a_newer_version_is_explained() =
        runComposeUiTest {
            open(settings = """{ "maps.provider": "later" }""")
            onNodeWithText("This app doesn't know the chosen map yet", substring = true).assertIsDisplayed()
        }

    @Test
    fun the_person_is_shown_only_after_both_said_yes() =
        runComposeUiTest {
            val location = FakeLocation(Access.Exact)
            val device = open(location)
            assertFalse(google.shown!!.showsPerson)

            device.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), true, "en")
            waitForIdle()
            assertTrue(google.shown!!.showsPerson)

            location.state.value = Access.Refused
            waitForIdle()
            assertFalse(google.shown!!.showsPerson)
        }

    @Test
    fun the_map_stays_where_it_was_moved() =
        runComposeUiTest {
            open()
            val next = MapPlace(23.7, 90.3, 15.0)
            google.move(next)
            openTab("Account")
            waitForIdle()
            openTab("Map")
            waitForIdle()
            assertEquals(next, google.shown?.place)
        }

    @Test
    fun the_test_map_moves_and_zooms_with_the_fingers() =
        runComposeUiTest {
            var place = dhaka
            setContent {
                TestMap.Show(
                    MapSetUp(
                        place,
                        listOf(MapPoint("1", 23.8103, 90.4125, "Hole")),
                        showsPerson = false,
                        isDark = false,
                    ),
                    { place = it },
                    Modifier.semantics { contentDescription = "Test map" },
                )
            }
            onNodeWithContentDescription("Test map").performTouchInput { swipeLeft() }
            assertTrue(place.longitude > dhaka.longitude)
            onNodeWithContentDescription("Test map").performTouchInput {
                pinch(
                    center - Offset(20f, 0f),
                    center - Offset(200f, 0f),
                    center + Offset(20f, 0f),
                    center + Offset(200f, 0f),
                )
            }
            assertTrue(place.zoom > dhaka.zoom)
            assertNull(TestMap.findProblem())
        }

    @Test
    fun moving_goes_around_the_world_and_stops_at_the_poles() {
        val back = Mercator.move(Mercator.move(dhaka, 100.0, 50.0), -100.0, -50.0)
        assertEquals(dhaka.latitude, back.latitude, 1e-9)
        assertEquals(dhaka.longitude, back.longitude, 1e-9)

        val edge = MapPlace(0.0, 179.99, 2.0)
        assertTrue(Mercator.move(edge, 10.0, 0.0).longitude < 0)
        assertEquals(-85.05, Mercator.move(edge, 0.0, 1e9).latitude, 0.01)
    }
}
