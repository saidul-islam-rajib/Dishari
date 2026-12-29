package platform.app

import platform.app.holemap.Place
import platform.app.holemap.Road
import platform.app.holemap.RoadHeight
import platform.app.holemap.RoadLine
import platform.app.holemap.RoadShape
import platform.app.holemap.angleBetween
import platform.app.holemap.toDirection
import platform.app.holemap.turn
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotNull
import kotlin.test.assertNull
import kotlin.test.assertTrue

class GeometryTest {
    private val start = Place(23.8, 90.4)

    private fun line(vararg points: Place) = RoadLine(RoadShape("r1", Road.Main, RoadHeight.Ground, points.toList()))

    @Test
    fun distances_and_directions_match_the_measured_earth() {
        listOf(
            Triple(start to Place(23.801, 90.4), 110.755, 0.0),
            Triple(start to Place(23.8, 90.401), 101.908, 90.0),
            Triple(start to Place(23.8013, 90.4021), 257.933, 56.067),
            Triple(start to Place(23.7988, 90.3985), 202.562, 228.995),
            Triple(Place(23.75, 90.38) to Place(23.759, 90.38), 996.792, 0.0),
            Triple(Place(0.0, 179.9995) to Place(0.0, -179.9995), 111.319, 90.0),
        ).forEach { (places, metres, direction) ->
            assertEquals(metres, places.first.metresTo(places.second), 0.1)
            assertEquals(direction, places.first.directionTo(places.second)!!, 0.05)
        }
        assertEquals(0.0, start.metresTo(start))
        assertNull(start.directionTo(start))
    }

    @Test
    fun a_moved_place_is_where_it_should_be() {
        val moved = start.moved(37.0, 250.0)
        assertEquals(23.80180269, moved.latitude, 0.000001)
        assertEquals(90.40147638, moved.longitude, 0.000001)
        assertEquals(250.0, start.metresTo(moved), 0.01)
    }

    @Test
    fun directions_go_round_across_north() {
        assertEquals(20.0, angleBetween(350.0, 10.0), 1e-9)
        assertEquals(20.0, turn(350.0, 10.0), 1e-9)
        assertEquals(-20.0, turn(10.0, 350.0), 1e-9)
        assertEquals(180.0, angleBetween(0.0, 180.0), 1e-9)
        assertEquals(0.0, angleBetween(0.0, 360.0), 1e-9)
        assertEquals(350.0, toDirection(-370.0 + 720.0), 1e-9)
        assertEquals(0.0, toDirection(720.0), 1e-9)
    }

    @Test
    fun a_place_beside_a_road_is_measured_along_and_aside() {
        val road = line(start, start.moved(0.0, 100.0), start.moved(0.0, 100.0).moved(90.0, 50.0))
        assertEquals(150.0, road.length, 0.05)

        val beside = assertNotNull(road.nearest(start.moved(0.0, 40.0).moved(270.0, 6.0)))
        assertEquals(40.0, beside.metresAlong, 0.05)
        assertEquals(6.0, beside.metresAside, 0.05)
        assertEquals(0.0, angleBetween(0.0, beside.direction), 0.05)

        val afterTheBend = assertNotNull(road.nearest(start.moved(0.0, 103.0).moved(90.0, 30.0)))
        assertEquals(130.0, afterTheBend.metresAlong, 0.05)
        assertEquals(90.0, afterTheBend.direction, 0.05)

        val before = assertNotNull(road.nearest(start.moved(180.0, 20.0)))
        assertEquals(0.0, before.metresAlong, 0.05)
        assertEquals(20.0, before.metresAside, 0.05)
    }

    @Test
    fun a_sharp_bend_is_told_apart_by_the_direction() {
        val far = start.moved(0.0, 100.0)
        val road = line(start, far, far.moved(180.0, 100.0).moved(90.0, 8.0))
        val between = start.moved(0.0, 30.0).moved(90.0, 3.0)

        assertEquals(30.0, road.nearest(between, 0.0, 45.0)!!.metresAlong, 0.5)
        assertEquals(170.0, road.nearest(between, 180.0, 45.0)!!.metresAlong, 1.0)
        assertNull(road.nearest(between, 90.0, 45.0))
        assertEquals(2, road.spots(between, 10.0).size)
        assertEquals(1, road.spots(between, 2.8).size)
    }

    @Test
    fun repeated_points_and_very_short_lines_are_no_problem() {
        val short = line(start, start, start.moved(90.0, 0.05), start.moved(90.0, 0.05))
        assertEquals(0.05, short.length, 0.001)
        assertTrue(short.nearest(start.moved(90.0, 5.0))!!.metresAside in 4.9..5.0)

        listOf(line(), line(start), line(start, start)).forEach {
            assertEquals(0.0, it.length)
            assertNull(it.nearest(start))
        }
    }
}
