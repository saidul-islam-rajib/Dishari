package platform.app

import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.Answers
import platform.app.connection.PhoneSystem
import platform.app.files.tolerantJson
import platform.app.holemap.Danger
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.RIDE_COUNTS
import platform.app.riding.RideCounts
import platform.app.riding.RideKeeper
import platform.app.riding.RideReport
import platform.app.riding.RideReports
import platform.app.riding.RideState
import platform.app.riding.RideTally
import platform.app.riding.Seat
import platform.app.riding.Vehicle
import platform.app.riding.WarningKind
import platform.app.signals.Delivery
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

@OptIn(ExperimentalCoroutinesApi::class)
class RideReportsTest : ScreenTest() {
    private val storage = MemoryStorage()
    private val answers = Answers(storage)
    private val received = mutableListOf<RideReport>()
    private val raw = mutableListOf<String>()
    private var isOnline = true
    private var status = HttpStatusCode.OK
    private val counts = RideCounts(minutes = 12, warnings = 3)

    private fun agree(isYes: Boolean = true) =
        answers.give(Agreement(RIDE_COUNTS, AgreementKind.Consent, 2), isYes, "en")

    private fun open() =
        RideReports(
            storage,
            fakeServer {
                if (!isOnline) throw IOException("off")
                raw += it.body.toByteArray().decodeToString()
                received += tolerantJson.decodeFromString<RideReport>(raw.last())
                json("{}", status)
            },
            answers,
            sampleApp,
            PhoneSystem.IPhone,
            "Invented One",
        )

    private fun TestScope.send(reports: RideReports) {
        backgroundScope.launch { reports.keepSent() }
        runCurrent()
    }

    @Test
    fun counts_go_out_without_any_place_or_time() =
        runTest {
            agree()
            val reports = open()
            reports.add(counts, Vehicle.Bus, Seat.Passenger)
            send(reports)
            val sent = received.single()
            assertEquals(RideReport(sent.id, "ios", "1.2.3", "Invented One", Vehicle.Bus, Seat.Passenger, counts), sent)
            assertEquals(0, reports.count)
            listOf("latitude", "place", "At", "account").forEach { assertTrue(it !in raw.single(), it) }
        }

    @Test
    fun an_offline_ride_is_sent_later_also_after_a_restart_and_keeps_its_number() =
        runTest {
            agree()
            isOnline = false
            val reports = open()
            reports.add(counts, Vehicle.Bus, Seat.Passenger)
            reports.add(counts.copy(minutes = 20), Vehicle.Bus, Seat.Passenger)
            send(reports)
            assertEquals(2, open().count)
            isOnline = true
            advanceTimeBy(1.minutes)
            assertEquals(listOf(12, 20), received.map { it.counts.minutes })
            assertEquals(2, received.map { it.id }.toSet().size)
            assertEquals(0, open().count)
        }

    @Test
    fun without_a_yes_nothing_is_kept_and_a_later_no_clears_what_waits() =
        runTest {
            val reports = open()
            reports.add(counts, Vehicle.Bus, Seat.Passenger)
            assertEquals(0, reports.count)
            agree()
            reports.add(counts, Vehicle.Bus, Seat.Passenger)
            isOnline = false
            send(reports)
            assertEquals(1, reports.count)
            agree(false)
            runCurrent()
            assertEquals(0, reports.count)
            isOnline = true
            advanceTimeBy(1.minutes)
            assertTrue(received.isEmpty())
        }

    @Test
    fun a_refused_report_is_not_sent_forever_and_a_broken_server_is_tried_again() =
        runTest {
            agree()
            val reports = open()
            status = HttpStatusCode.InternalServerError
            reports.add(counts, Vehicle.Bus, Seat.Passenger)
            send(reports)
            assertEquals(1, reports.count)
            status = HttpStatusCode.BadRequest
            advanceTimeBy(1.minutes)
            assertEquals(0, reports.count)
            assertEquals(1, received.map { it.id }.toSet().size)
        }

    @Test
    fun a_very_short_ride_is_left_out_and_only_the_newest_wait() =
        runTest {
            agree()
            val reports = open()
            reports.add(RideCounts(warnings = 1), Vehicle.Bus, Seat.Passenger)
            assertEquals(0, reports.count)
            repeat(25) { reports.add(counts, Vehicle.Bus, Seat.Passenger) }
            assertEquals(20, reports.count)
        }

    @Test
    fun parking_is_not_counted_as_a_pause() {
        val tally = RideTally(0.seconds, 5.seconds, 80, 0)
        var now = 0.seconds

        fun pass(
            seconds: Int,
            state: RideState,
            isMoving: Boolean,
        ) = repeat(seconds) {
            now += 1.seconds
            tally.take(now, state, isMoving)
        }
        pass(120, RideState.Warning, true)
        pass(30, RideState.Paused, false)
        pass(60, RideState.NoMap, true)
        pass(1200, RideState.Paused, false)
        listOf(WarningKind.Full, WarningKind.Full, WarningKind.Repeat, WarningKind.Late).forEach(tally::count)
        listOf(Delivery.Given, Delivery.Replaced, Delivery.Lost).forEach(tally::count)
        assertEquals(RideCounts(3, 30, 60, 2, 1, 1, 1, 1, 0, 5), tally.finish(75))
        assertNull(tally.finish(null).batteryUsed)
        assertNull(tally.finish(90).batteryUsed)
    }

    @Test
    fun time_in_which_the_phone_slept_counts_as_paused() {
        val tally = RideTally(0.seconds, 5.seconds, null, 1)
        tally.take(60.seconds, RideState.Warning, true)
        assertEquals(RideCounts(minutes = 1, pausedSeconds = 60, restarts = 1), tally.finish(50))
    }

    @Test
    fun a_ride_gives_its_counts_when_it_ends_and_says_when_the_phone_stopped_it() {
        val start = Place(23.8, 90.4)
        val hole = start.moved(0.0, 400.0).let { Danger("a", "pothole", it.latitude, it.longitude, 0) }
        val ended = mutableListOf<RideCounts>()
        val saved = MemoryStorage()
        var now = 1000.seconds
        var metres = 0.0

        fun openKeeper() =
            RideKeeper(
                MutableStateFlow(builtInSettings()),
                MutableStateFlow(mapWith(listOf(hole))),
                saved,
                { now },
                onEnd = { ended += it },
            )

        fun RideKeeper.ride(seconds: Int) =
            repeat(seconds) {
                now += 1.seconds
                metres += 10
                take(Fix(start.moved(0.0, metres), 4.0, now, 10.0, direction = 0.0))
                check()
            }
        val first = openKeeper()
        first.stop()
        assertTrue(ended.isEmpty())
        first.ride(130)
        first.count(Delivery.Lost)
        val second = openKeeper()
        first.stop()
        val counts = ended.single()
        assertEquals(
            listOf(2, 0, 0, 1),
            counts.run { listOf(minutes, noMapSeconds, restarts, failures) },
        )
        assertTrue(counts.warnings > 0)
        assertTrue(counts.pausedSeconds <= 1)

        second.ride(70)
        second.stop()
        assertEquals(1, ended.last().restarts)
    }
}
