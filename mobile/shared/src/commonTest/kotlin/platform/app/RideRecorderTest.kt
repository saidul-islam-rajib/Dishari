package platform.app

import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.currentTime
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.buffered
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.files.SystemTemporaryDirectory
import kotlinx.io.readString
import kotlinx.io.writeString
import platform.app.collecting.BumpNote
import platform.app.collecting.BumpRules
import platform.app.collecting.FilmEnd
import platform.app.collecting.FilmNews
import platform.app.collecting.FilmPart
import platform.app.collecting.FilmPlan
import platform.app.collecting.FilmState
import platform.app.collecting.Motion
import platform.app.collecting.NoFilmCamera
import platform.app.collecting.NoMotion
import platform.app.collecting.RideBook
import platform.app.collecting.RideRecorder
import platform.app.collecting.RideShelf
import platform.app.files.tolerantJson
import platform.app.holemap.Place
import platform.app.riding.CalmPhone
import platform.app.riding.Fix
import platform.app.riding.PhoneState
import platform.app.riding.RideKeeper
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds
import kotlin.uuid.Uuid

@OptIn(ExperimentalCoroutinesApi::class)
class RideRecorderTest : ScreenTest() {
    private val folder = Path(SystemTemporaryDirectory, "rides-${Uuid.random()}")
    private val shelf = RideShelf(folder)
    private val camera = FakeFilmCamera()
    private val motions = MutableSharedFlow<Motion>()
    private val settings = MutableStateFlow(builtInSettings())
    private val bumpRules = BumpRules.from(settings.value)
    private var isHot = false
    private var battery: Int? = 80
    private val told = mutableListOf<FilmNews>()
    private var free = Long.MAX_VALUE
    private var kept = 0
    private val phone =
        object : PhoneState by CalmPhone {
            override fun readBattery() = battery

            override fun isTooHot() = isHot

            override fun readFreeMegabytes(folder: Path) = free
        }

    private fun TestScope.elapsed() = currentTime.milliseconds + 1000.seconds

    private fun TestScope.createRides() =
        RideKeeper(
            settings,
            MutableStateFlow(mapWith(emptyList())),
            MemoryStorage(),
            { elapsed() },
            onFix = shelf::take,
        )

    private fun TestScope.record(rides: RideKeeper = createRides()): RideRecorder {
        val clock =
            object : Clock {
                override fun now() = Replay.noon + currentTime.milliseconds
            }
        val recorder =
            RideRecorder(
                camera,
                { motions },
                shelf,
                rides,
                phone,
                settings,
                { elapsed() },
                { kept++ },
                told::add,
                clock,
            )
        backgroundScope.launch { recorder.run() }
        backgroundScope.launch { recorder.start() }
        runCurrent()
        return recorder
    }

    private fun fix(
        at: Int,
        isPretended: Boolean = false,
    ) = Fix(Place(23.8, 90.4), 4.5, 1000.seconds + at.seconds, 10.0, direction = 90.0, isPretended = isPretended)

    private fun read(name: String): String {
        val path = Path(folder, shelf.finished().single().id, name)
        return SystemFileSystem.source(path).buffered().use { it.readString() }
    }

    @Test
    fun a_ride_keeps_video_places_and_bumps_with_one_time() =
        runTest {
            val rides = createRides()
            val recorder = record(rides)
            assertEquals(FilmState.Filming, recorder.film.value)
            assertEquals(1, kept)
            assertTrue(shelf.finished().isEmpty())

            rides.take(fix(-1))
            rides.take(fix(0))
            rides.take(fix(2))
            rides.take(fix(3, isPretended = true))
            DrawnRoad(from = 998.seconds)
                .shake(2.5.seconds..2.6.seconds, 9.0)
                .samples(until = 6.seconds)
                .forEach { motions.emit(it) }
            advanceTimeBy(10.seconds)
            recorder.stop()
            runCurrent()

            val ride = shelf.finished().single()
            assertEquals(listOf(FilmPart("video-1.mp4", 0, 10_000)), ride.parts.map { it.copy(id = "") })
            assertEquals(Replay.noon to Replay.noon + 10.seconds, ride.startedAt to ride.endedAt)
            assertEquals(
                "0,23.8,90.4,4.5,10.0,90.0,0\n2000,23.8,90.4,4.5,10.0,90.0,0\n3000,23.8,90.4,4.5,10.0,90.0,1\n",
                read(RideBook.PLACES),
            )
            val bump = tolerantJson.decodeFromString<BumpNote>(read(RideBook.BUMPS))
            assertTrue(bump.atMs in 480..560)
            assertEquals(FilmState.Off, recorder.film.value)
            assertEquals(1, camera.closed)
            assertTrue(rides.now.value != null)
        }

    @Test
    fun a_long_ride_is_kept_in_pieces() =
        runTest {
            val recorder = record()
            advanceTimeBy(3.minutes)
            camera.end(FilmEnd.Complete)
            advanceTimeBy(1.seconds)
            recorder.stop()
            runCurrent()
            assertEquals(
                listOf(FilmPart("video-1.mp4", 0, 180_000), FilmPart("video-2.mp4", 180_000, 181_000)),
                shelf
                    .finished()
                    .single()
                    .parts
                    .map { it.copy(id = "") },
            )
            assertEquals(FilmPlan(3.minutes, 1080, 60, 12_000_000, 500), camera.plans.first())
        }

    @Test
    fun the_end_of_the_ride_ends_the_recording() =
        runTest {
            val rides = createRides()
            val recorder = record(rides)
            rides.stop()
            runCurrent()
            assertFalse(recorder.isWanted.value)
            assertEquals(1, shelf.finished().size)
        }

    @Test
    fun a_hot_phone_stops_only_the_video_until_it_is_cooler() =
        runTest {
            val rides = createRides()
            val recorder = record(rides)
            isHot = true
            advanceTimeBy(6.seconds)
            assertEquals(FilmState.TooHot, recorder.film.value)
            assertEquals(listOf("video-1.mp4"), camera.finished)
            rides.take(fix(6))
            assertTrue(rides.now.value != null)

            isHot = false
            advanceTimeBy(6.seconds)
            assertEquals(FilmState.Filming, recorder.film.value)
            recorder.stop()
            runCurrent()
            assertEquals(
                2,
                shelf
                    .finished()
                    .single()
                    .parts.size,
            )
            assertTrue(read(RideBook.PLACES).startsWith("6000,"))
        }

    @Test
    fun a_low_battery_stops_the_video_and_never_the_warnings() =
        runTest {
            val rides = createRides()
            val recorder = record(rides)
            battery = 21
            advanceTimeBy(6.seconds)
            assertEquals(FilmState.Filming, recorder.film.value)

            battery = 20
            advanceTimeBy(5.seconds)
            assertEquals(FilmState.LowBattery, recorder.film.value)
            assertEquals(listOf(FilmNews.Stopped), told)
            isHot = true
            advanceTimeBy(30.seconds)
            assertEquals(listOf(FilmNews.Stopped), told)
            assertTrue(rides.now.value != null)
            assertTrue(recorder.isWanted.value)

            battery = null
            isHot = false
            advanceTimeBy(6.seconds)
            assertEquals(FilmState.Filming, recorder.film.value)
            assertEquals(listOf(FilmNews.Stopped, FilmNews.Back), told)
        }

    @Test
    fun the_empty_phone_that_records_leaves_the_other_phone_alone() =
        runTest {
            battery = 5
            val recorder = record()
            assertEquals(FilmState.LowBattery, recorder.film.value)
            assertTrue(camera.plans.isEmpty())
            val other = createRides()
            other.start()
            other.take(fix(1))
            assertTrue(other.now.value != null)
            assertTrue(other.lastPlace != null)
        }

    @Test
    fun a_full_phone_takes_no_video() =
        runTest {
            free = 1999
            val recorder = record()
            assertEquals(FilmState.PhoneFull, recorder.film.value)
            assertTrue(camera.plans.isEmpty())
            free = 2000
            advanceTimeBy(6.seconds)
            assertEquals(FilmState.Filming, recorder.film.value)
        }

    @Test
    fun a_call_that_takes_the_camera_is_waited_for() =
        runTest {
            val recorder = record()
            camera.isFree = false
            camera.end(FilmEnd.Interrupted)
            advanceTimeBy(7.seconds)
            assertEquals(FilmState.CameraBusy, recorder.film.value)
            camera.isFree = true
            advanceTimeBy(5.seconds)
            assertEquals(FilmState.Filming, recorder.film.value)
            recorder.stop()
            runCurrent()
            assertEquals(
                listOf("video-1.mp4", "video-2.mp4"),
                shelf
                    .finished()
                    .single()
                    .parts
                    .map { it.file },
            )
        }

    @Test
    fun a_refused_camera_starts_no_ride() =
        runTest {
            camera.isAllowed = false
            val rides = createRides()
            val recorder = record(rides)
            assertEquals(FilmState.NotAllowed, recorder.film.value)
            assertNull(rides.now.value)
            assertEquals(0, kept)
        }

    @Test
    fun after_a_sudden_stop_whole_pieces_are_kept_and_the_broken_one_goes() =
        runTest {
            val book = RideShelf(folder).begin(Replay.noon, 1000.seconds, bumpRules)
            listOf(1, 2).forEach {
                val path = book.nameNextPart("mp4")
                SystemFileSystem.sink(path).buffered().use { file -> file.writeString("video") }
                book.startPart(path, 1000.seconds)
                if (it == 1) book.endPart(path, 1060.seconds)
            }
            book.take(fix(5))
            book.take(fix(70))
            assertTrue(shelf.finished().isEmpty())

            shelf.repair()
            val ride = shelf.finished().single()
            assertEquals(listOf(FilmPart("video-1.mp4", 0, 60_000)), ride.parts.map { it.copy(id = "") })
            assertEquals(Replay.noon + 70.seconds, ride.endedAt)
            assertFalse(SystemFileSystem.exists(Path(book.folder, "video-2.mp4")))
            shelf.repair()
            assertEquals(ride, shelf.finished().single())
        }

    @Test
    fun a_broken_or_strange_folder_stops_nothing() {
        shelf.repair()
        assertTrue(shelf.finished().isEmpty())
        val strange = Path(folder, "strange")
        SystemFileSystem.createDirectories(strange)
        SystemFileSystem.createDirectories(Path(folder, "empty"))
        SystemFileSystem.sink(Path(strange, "ride.json")).buffered().use { it.writeString("{") }
        shelf.repair()
        assertTrue(shelf.finished().isEmpty())
        shelf.remove("strange")
        shelf.remove("strange")
        assertFalse(SystemFileSystem.exists(strange))
    }

    @Test
    fun rides_are_listed_by_their_start() {
        listOf(2, 1).forEach {
            shelf.begin(Replay.noon + it.hours, 0.seconds, bumpRules)
            shelf.end(Replay.noon + it.hours)
        }
        shelf.end(Replay.noon)
        assertEquals(listOf(1.hours, 2.hours), shelf.finished().map { it.startedAt - Replay.noon })
    }

    @Test
    fun a_phone_without_a_camera_films_nothing() =
        runTest {
            assertFalse(NoFilmCamera.askRight())
            assertEquals(FilmEnd.Interrupted, NoFilmCamera.film(folder, FilmPlan.from(settings.value)) {})
            NoFilmCamera.close()
            NoMotion.samples().collect { error("no motion") }
        }
}
