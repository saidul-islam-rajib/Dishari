package platform.app

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.cValue
import kotlinx.cinterop.useContents
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.resetMain
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.test.setMain
import kotlinx.io.files.Path
import platform.AVFoundation.AVErrorMaximumDurationReached
import platform.CoreMotion.CMAcceleration
import platform.Foundation.NSError
import platform.app.collecting.FilmEnd
import platform.app.collecting.FilmPlan
import platform.app.collecting.FormatSize
import platform.app.collecting.IosFilmCamera
import platform.app.collecting.chooseFormat
import platform.app.collecting.readEnd
import platform.app.collecting.toMotion
import platform.app.riding.IosPhoneState
import kotlin.test.AfterTest
import kotlin.test.BeforeTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

@OptIn(ExperimentalCoroutinesApi::class, ExperimentalForeignApi::class)
class IosFilmTest {
    private val plan = FilmPlan(3.minutes, 1080, 60, 12_000_000, 500)

    @BeforeTest
    fun start() = Dispatchers.setMain(StandardTestDispatcher())

    @AfterTest
    fun end() = Dispatchers.resetMain()

    private fun choose(vararg sizes: Pair<Int, Double>): String? {
        val known = sizes.map { (lines, frames) -> FormatSize("$lines at ${frames.toInt()}", lines, frames) }
        return chooseFormat(known, plan)?.format
    }

    @Test
    fun the_camera_uses_the_calmest_size_that_is_fast_enough() {
        assertEquals("1080 at 60", choose(720 to 60.0, 1080 to 30.0, 1080 to 240.0, 1080 to 60.0, 2160 to 60.0))
        assertEquals("1080 at 30", choose(1080 to 24.0, 1080 to 30.0, 720 to 60.0))
        assertEquals("720 at 60", choose(480 to 60.0, 720 to 60.0))
        assertNull(choose())
    }

    @Test
    fun a_full_piece_is_complete_and_a_lost_camera_is_not() {
        assertEquals(FilmEnd.Complete, readEnd(null))
        assertEquals(FilmEnd.Complete, readEnd(NSError("film", AVErrorMaximumDurationReached, null)))
        assertEquals(FilmEnd.Interrupted, readEnd(NSError("film", -1, null)))
    }

    @Test
    fun a_phone_without_a_camera_or_a_right_films_nothing() =
        runTest {
            val camera = IosFilmCamera(isThere = { false }, askForRight = { false }) { null }
            assertFalse(camera.isPossible)
            assertFalse(camera.askRight())
            assertEquals("mov", camera.ending)
            assertEquals(FilmEnd.Interrupted, camera.film(Path("ride"), plan) {})
            camera.close()
        }

    @Test
    fun movement_has_the_same_direction_and_unit_as_on_android() {
        val still =
            cValue<CMAcceleration> {
                x = 0.0
                y = -0.5
                z = -1.0
            }
        still.useContents {
            val motion = toMotion(1.seconds)
            assertEquals(1.seconds, motion.at)
            assertEquals(listOf(4.903325, 9.80665), listOf(motion.y, motion.z))
        }
    }

    @Test
    fun heat_and_free_space_are_known() {
        val phone = IosPhoneState({ true }, {})
        assertFalse(phone.isTooHot())
        assertTrue(phone.readFreeMegabytes(Path("rides")) in 1..<Long.MAX_VALUE)
    }
}
