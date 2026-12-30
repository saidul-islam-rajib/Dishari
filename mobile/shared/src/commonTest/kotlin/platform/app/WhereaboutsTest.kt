package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.flow.flowOf
import kotlinx.io.IOException
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.LOCATION
import platform.app.emergency.NearRoad
import platform.app.emergency.Spot
import platform.app.emergency.Whereabouts
import platform.app.emergency.nearestLandmark
import platform.app.emergency.nearestRoad
import platform.app.emergency.toFiveDecimals
import platform.app.holemap.Cell
import platform.app.holemap.Landmark
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.holemap.Road
import platform.app.holemap.RoadHeight
import platform.app.holemap.RoadShape
import platform.app.location.Access
import platform.app.riding.Fix
import platform.app.riding.LocationSource
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.time.Clock
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

@OptIn(ExperimentalTestApi::class)
class WhereaboutsTest : ScreenTest() {
    private val here = Place(23.75, 90.38)
    private val settings = builtInSettings()
    private var time = Instant.parse("2027-01-01T06:00:00Z")
    private val clock =
        object : Clock {
            override fun now() = time
        }

    private fun fix(
        accuracy: Double = 8.0,
        direction: Double? = null,
        isPretended: Boolean = false,
    ) = Fix(here, accuracy, 1.seconds, direction = direction, isPretended = isPretended)

    private fun road(
        name: String?,
        metresAway: Double,
    ): RoadShape {
        val start = here.moved(90.0, metresAway)
        return RoadShape(
            name + metresAway,
            Road.Main,
            RoadHeight.Ground,
            listOf(start.moved(180.0, 300.0), start.moved(0.0, 300.0)),
            name = name,
        )
    }

    private fun map(
        vararg roads: RoadShape,
        landmarks: List<Landmark> = emptyList(),
    ) = MapCopy(cells = mapOf("a" to Cell("a", "1", emptyList(), roads.toList(), landmarks)))

    private fun landmark(
        name: String,
        metresAway: Double,
    ) = here.moved(0.0, metresAway).let { Landmark(name, name, it.latitude, it.longitude) }

    private fun spot(accuracy: Double = 8.0) = Spot(here, accuracy, time)

    private fun ComposeUiTest.openEmergency(device: Device) {
        setContent { App(device) }
        waitForIdle()
        onNode(hasText("SOS") and hasClickAction()).performClick()
        waitForIdle()
    }

    @Test
    fun the_nearest_named_road_is_told_and_never_more_surely_than_it_is_known() {
        assertEquals(
            NearRoad("Near Road", true),
            map(road("Far Road", 60.0), road("Near Road", 5.0)).nearestRoad(spot(), settings),
        )
        assertEquals(NearRoad("Near Road", false), map(road("Near Road", 5.0)).nearestRoad(spot(80.0), settings))
        assertEquals(
            NearRoad("Far Road", false),
            map(road(null, 5.0), road("Far Road", 60.0)).nearestRoad(spot(), settings),
        )
    }

    @Test
    fun an_unnamed_or_distant_road_is_not_told() {
        assertNull(map(road(null, 5.0)).nearestRoad(spot(), settings))
        assertNull(map(road("Far Road", 150.0)).nearestRoad(spot(), settings))
        assertNull(MapCopy().nearestRoad(spot(), settings))
    }

    @Test
    fun the_nearest_landmark_is_told_only_within_its_distance() {
        val near = map(landmarks = listOf(landmark("Far Tower", 700.0), landmark("Near Tower", 200.0)))
        assertEquals("Near Tower", near.nearestLandmark(spot(), settings)?.name)
        assertNull(map(landmarks = listOf(landmark("Far Tower", 1500.0))).nearestLandmark(spot(), settings))
    }

    @Test
    fun a_position_is_written_with_five_decimals() {
        assertEquals("23.75000", 23.75.toFiveDecimals())
        assertEquals("90.00001", 90.000012.toFiveDecimals())
        assertEquals("-0.50000", (-0.5).toFiveDecimals())
        assertEquals("0.00000", (-0.000001).toFiveDecimals())
    }

    @Test
    fun the_last_place_is_kept_for_the_next_start_with_its_age_and_direction() {
        val storage = MemoryStorage()
        val whereabouts = Whereabouts(storage, clock)
        assertNull(whereabouts.last.value)
        whereabouts.take(fix(direction = 350.0))
        time += 5.seconds
        whereabouts.take(fix())
        whereabouts.take(fix(isPretended = true, accuracy = 1.0))

        val last = whereabouts.last.value!!
        assertEquals(0, last.wind)
        assertEquals(8.0, last.accuracyMetres)
        time += 10.minutes
        assertEquals(10.minutes, last.age(time))
        assertEquals(0.seconds, last.age(last.at - 1.minutes))
        assertEquals(here, Whereabouts(storage, clock).last.value?.place)
    }

    @Test
    fun without_a_place_the_page_says_what_to_look_for() =
        runComposeUiTest {
            openEmergency(fakeDevice())

            onNodeWithText("The app doesn't know where you are.", substring = true).assertExists()
        }

    @Test
    fun an_old_place_shows_its_age_without_internet() =
        runComposeUiTest {
            val storage = MemoryStorage()
            storage.write(
                "last-spot",
                """{"place":{"latitude":23.75,"longitude":90.38},"accuracyMetres":43.0,"at":"2026-01-01T00:00:00Z"}""",
            )
            openEmergency(fakeDevice(storage) { throw IOException("no internet") })

            onNodeWithText("Position 23.75000, 90.38000", substring = true).assertExists()
            onNodeWithText("Accurate to about 40 metres", substring = true).assertExists()
            onNodeWithText("This is old.", substring = true).assertExists()
            onNodeWithText("You were going", substring = true).assertDoesNotExist()
        }

    @Test
    fun the_open_page_reads_a_new_place_when_it_may() =
        runComposeUiTest {
            val source = LocationSource { flowOf(fix(direction = 90.0)) }
            val device = fakeDevice(location = FakeLocation(Access.Exact), locations = source)
            device.answers.give(Agreement(LOCATION, AgreementKind.Consent, 1), true, "en")
            openEmergency(device)

            onNodeWithText("Read just now", substring = true).assertExists()
            onNodeWithText("You were going east", substring = true).assertExists()
        }
}
