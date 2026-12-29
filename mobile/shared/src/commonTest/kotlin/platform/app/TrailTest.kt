package platform.app

import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.Trail
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.time.Duration.Companion.seconds

class TrailTest {
    private val start = Place(23.8, 90.4)

    private fun at(
        metres: Double,
        accuracy: Double = 5.0,
        isPretended: Boolean = false,
    ) = Fix(start.moved(0.0, metres), accuracy, 1.seconds, isPretended = isPretended)

    @Test
    fun the_nearest_place_of_the_way_is_found() {
        val trail = Trail(50.0)
        assertNull(trail.nearestTo(start))
        listOf(0.0, 10.0, 100.0, 200.0).forEach { trail.take(at(it)) }
        assertEquals(start.moved(0.0, 100.0), trail.nearestTo(start.moved(0.0, 120.0))?.place)
        assertEquals(start, trail.nearestTo(start.moved(0.0, 10.0))?.place)
    }

    @Test
    fun unsure_and_broken_places_are_left_out() {
        val trail = Trail(50.0)
        trail.take(at(0.0, accuracy = 50.1))
        trail.take(Fix(Place(Double.NaN, 90.4), 5.0, 1.seconds))
        assertNull(trail.nearestTo(start))
    }

    @Test
    fun only_the_last_places_are_kept() {
        val trail = Trail(50.0, mostPoints = 2)
        listOf(0.0, 100.0, 200.0).forEach { trail.take(at(it)) }
        assertEquals(start.moved(0.0, 100.0), trail.nearestTo(start)?.place)
    }

    @Test
    fun a_pretended_place_is_kept_even_where_the_phone_stood() {
        val trail = Trail(50.0, mostPoints = 1)
        trail.take(at(0.0))
        trail.take(at(1.0, isPretended = true))
        assertEquals(true, trail.nearestTo(start)?.isPretended)
    }
}
