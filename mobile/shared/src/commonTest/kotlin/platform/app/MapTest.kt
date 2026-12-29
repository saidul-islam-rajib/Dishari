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
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.pinch
import androidx.compose.ui.test.swipeLeft
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.io.IOException
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.LOCATION
import platform.app.holemap.Place
import platform.app.location.Access
import platform.app.looks.rememberSigns
import platform.app.maps.MapAdapter
import platform.app.maps.MapPlace
import platform.app.maps.MapPoint
import platform.app.maps.MapSetUp
import platform.app.maps.Mercator
import platform.app.maps.TestMap
import platform.app.maps.describeAge
import platform.app.riding.Fix
import platform.app.support.PhonePart
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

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

    private val index =
        """{"cellDegrees":0.02,"area":[],"types":"1","conditions":[],"cells":[{"key":"1190_4520","version":"1"}]}"""
    private val types =
        """[{"key":"pothole","on":true,"canBeMuted":false,"texts":{"en":{"name":"Pothole","warning":"Pothole ahead"}}}]"""

    private fun cellWith(vararg places: Pair<Double, Double>) =
        places
            .mapIndexed { at, (north, east) -> """{"id":"$at","type":"pothole","latitude":$north,"longitude":$east}""" }
            .joinToString(prefix = """[{"key":"1190_4520","version":"1","dangers":[""", postfix = "]}]")

    private fun ComposeUiTest.openWithHoles(
        cell: String,
        settings: String = "{}",
    ): Device {
        val device =
            fakeDevice(maps = mapOf("google" to google), missing = setOf(PhonePart.Motion)) {
                val path = it.url.encodedPath
                when {
                    path.endsWith("danger-types") -> json(types)
                    path.endsWith("cells") -> json(cell)
                    path.endsWith("hole-map") -> json(index)
                    else -> json(settings)
                }
            }
        setContent { App(device) }
        waitForIdle()
        return device
    }

    @Test
    fun the_nearest_holes_are_on_the_map_with_their_names() =
        runComposeUiTest {
            openWithHoles(cellWith(23.9 to 90.4, 23.81 to 90.41, 23.82 to 90.41), """{ "maps.most_points": "2" }""")
            assertEquals(listOf("1", "2"), google.shown?.points?.map { it.id })
            assertEquals(
                "Pothole",
                google.shown
                    ?.points
                    ?.first()
                    ?.title,
            )
            onNodeWithText("Last updated just now").assertExists()
            onNodeWithText("No holes are known here yet.").assertDoesNotExist()
        }

    @Test
    fun a_map_without_holes_says_so() =
        runComposeUiTest {
            openWithHoles(cellWith())
            onNodeWithText("No holes are known here yet.").assertExists()
        }

    @Test
    fun during_a_ride_the_map_follows_and_asks_nothing() =
        runComposeUiTest {
            val device = openWithHoles(cellWith())
            onNodeWithText("I understand").assertExists()
            assertFalse(google.shown!!.follows)
            CoroutineScope(Dispatchers.Unconfined).launch {
                val rides = device.open().rides
                rides.start()
                rides.take(Fix(Place(23.75, 90.38), 4.0, device.elapsed.now(), 10.0, direction = 0.0))
                rides.check()
            }
            waitForIdle()
            onNodeWithContentDescription("Show the map").performClick()
            waitForIdle()
            assertTrue(google.shown!!.follows)
            assertEquals(23.75, google.shown!!.place.latitude, 0.001)
            onNodeWithText("I understand").assertDoesNotExist()
        }

    @Test
    fun during_a_ride_the_opposite_side_leaves_the_map_and_returns_after_it() =
        runComposeUiTest {
            val sides =
                listOf(
                    0,
                    180,
                ).joinToString(prefix = """[{"key":"1190_4520","version":"1","dangers":[""", postfix = "]}]") {
                    """{"id":"$it","type":"pothole","latitude":23.751,"longitude":90.38,"direction":$it}"""
                }
            val device = openWithHoles(sides)
            val rides = device.open().rides
            assertEquals(
                setOf("0", "180"),
                google.shown!!
                    .points
                    .map { it.id }
                    .toSet(),
            )
            CoroutineScope(Dispatchers.Unconfined).launch {
                rides.start()
                rides.take(Fix(Place(23.75, 90.38), 4.0, device.elapsed.now(), 10.0, direction = 0.0))
                rides.check()
            }
            waitForIdle()
            onNodeWithContentDescription("Show the map").performClick()
            waitForIdle()
            assertEquals(listOf("0"), google.shown!!.points.map { it.id })
            rides.stop()
            waitForIdle()
            assertEquals(2, google.shown!!.points.size)
        }

    @Test
    fun the_age_of_the_map_is_told_in_the_right_unit() {
        val ages = listOf(59.seconds, 59.minutes, 23.hours, 47.hours, 72.hours).map(::describeAge)
        assertEquals(
            listOf<Pair<String, Long>>(
                "app.updated_now" to 0,
                "app.updated_minutes" to 59,
                "app.updated_hours" to 23,
                "app.updated_day" to 1,
                "app.updated_days" to 3,
            ),
            ages,
        )
    }

    @Test
    fun without_internet_nothing_that_needs_it_can_be_pressed() =
        runComposeUiTest {
            var isOnline = false
            val device = fakeDevice { if (isOnline) json("{}") else throw IOException("off") }
            setContent { App(device) }
            waitForIdle()
            openTab("Account")
            onNode(hasSetTextAction()).performTextInput("01712345678")
            onNodeWithText("Needs internet").assertIsDisplayed()
            onNodeWithText("Send me a code").assertIsNotEnabled()

            isOnline = true
            mainClock.advanceTimeBy(60_000)
            waitForIdle()
            onNodeWithText("Needs internet").assertDoesNotExist()
            onNodeWithText("Send me a code").assertIsEnabled()
        }

    @Test
    fun the_test_map_moves_and_zooms_with_the_fingers() =
        runComposeUiTest {
            var place = dhaka
            showDesigned {
                TestMap.Show(
                    MapSetUp(
                        place,
                        listOf(
                            MapPoint("1", 23.8103, 90.4125, "Hole", "pothole"),
                            MapPoint("2", 23.81, 90.41, "Other"),
                        ),
                        showsPerson = false,
                        isDark = false,
                        signs = rememberSigns(setOf("pothole")),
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
