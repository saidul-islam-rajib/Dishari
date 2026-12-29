package platform.app

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.async
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.TestResult
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.resetMain
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.test.setMain
import kotlinx.io.files.Path
import platform.app.collecting.FilmEnd
import platform.app.collecting.FilmPlan
import platform.app.collecting.FilmRoll
import platform.app.collecting.RollCamera
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

@OptIn(ExperimentalCoroutinesApi::class)
class RollCameraTest {
    private class FakeRoll(
        private val starts: Boolean = true,
    ) : FilmRoll {
        lateinit var onEnd: (FilmEnd) -> Unit
        var stops = 0
        var isClosed = false

        override fun start(
            path: Path,
            plan: FilmPlan,
            onStart: () -> Unit,
            onEnd: (FilmEnd) -> Unit,
        ) {
            this.onEnd = onEnd
            if (starts) onStart()
        }

        override fun stop() {
            stops++
            onEnd(FilmEnd.Complete)
        }

        override fun close() {
            isClosed = true
        }
    }

    private val plan = FilmPlan(3.minutes, 1080, 60, 12_000_000, 500)
    private val path = Path("video-1.mp4")

    private fun check(action: suspend TestScope.() -> Unit): TestResult =
        runTest {
            Dispatchers.setMain(StandardTestDispatcher(testScheduler))

            try {
                action()
            } finally {
                Dispatchers.resetMain()
            }
        }

    @Test
    fun one_open_camera_takes_every_piece_until_it_is_closed() =
        check {
            val rolls = mutableListOf<FakeRoll>()
            val camera = RollCamera { FakeRoll().also(rolls::add) }
            var starts = 0
            repeat(2) {
                val piece = async { camera.film(path, plan) { starts++ } }
                runCurrent()
                rolls.single().onEnd(FilmEnd.Complete)
                assertEquals(FilmEnd.Complete, piece.await())
            }
            assertEquals(2, starts)
            camera.close()
            assertTrue(rolls.single().isClosed)
            camera.close()
        }

    @Test
    fun a_recording_that_is_ended_is_still_written_to_its_end() =
        check {
            val roll = FakeRoll()
            val piece = launch { RollCamera { roll }.film(path, plan) {} }
            runCurrent()
            piece.cancel()
            piece.join()
            assertEquals(1, roll.stops)
        }

    @Test
    fun a_camera_that_gives_no_picture_in_ten_seconds_is_let_go() =
        check {
            val roll = FakeRoll(starts = false)
            var starts = 0
            val piece = async { RollCamera { roll }.film(path, plan) { starts++ } }
            advanceTimeBy(11.seconds)
            assertEquals(FilmEnd.Interrupted, piece.await())
            assertEquals(0, starts)
            assertTrue(roll.isClosed)
        }

    @Test
    fun a_camera_that_can_not_open_is_tried_again_later() =
        check {
            listOf(IllegalArgumentException(), IllegalStateException()).forEach { fault ->
                assertEquals(FilmEnd.Interrupted, RollCamera { throw fault }.film(path, plan) {})
            }
            assertEquals(FilmEnd.Interrupted, RollCamera { null }.film(path, plan) {})
        }
}
