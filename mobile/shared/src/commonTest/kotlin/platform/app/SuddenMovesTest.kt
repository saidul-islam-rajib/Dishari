package platform.app

import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.account.Session
import platform.app.agreements.Agreement
import platform.app.agreements.AgreementKind
import platform.app.agreements.Answers
import platform.app.files.tolerantJson
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.MoveKind
import platform.app.riding.MoveRules
import platform.app.riding.SUDDEN_MOVES
import platform.app.riding.SuddenMove
import platform.app.riding.SuddenMoveFinder
import platform.app.riding.SuddenMoveMark
import platform.app.riding.SuddenMoves
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

@OptIn(ExperimentalCoroutinesApi::class)
class SuddenMovesTest : ScreenTest() {
    private val start = Place(23.8, 90.4)
    private val storage = MemoryStorage()
    private val safe = MemoryStorage()
    private val answers = Answers(storage)
    private val received = mutableListOf<SuddenMoveMark>()
    private var isOnline = true
    private var status = HttpStatusCode.OK
    private var passed = 25.minutes
    private val clock =
        object : Clock {
            override fun now() = Replay.noon + passed
        }

    private val server =
        fakeServer(
            answer = { request ->
                when (request.url.encodedPath.removePrefix("/api/")) {
                    "accounts/connect/token" -> {
                        json("""{ "access_token": "a", "refresh_token": "r" }""")
                    }

                    "evidence/sudden-moves" -> {
                        if (!isOnline) throw IOException("off")
                        received +=
                            tolerantJson.decodeFromString<SuddenMoveMark>(request.body.toByteArray().decodeToString())
                        json("{}", status)
                    }

                    else -> {
                        json("{}")
                    }
                }
            },
        )

    private fun fixes(
        vararg kmh: Double?,
        directions: List<Double?> = emptyList(),
        accuracy: Double = 5.0,
        every: Duration = 1.seconds,
        from: Duration = 100.seconds,
        directionAccuracy: Double? = null,
        isPretended: Boolean = false,
    ) = kmh.mapIndexed { index, speed ->
        Fix(
            start.moved(0.0, index * 10.0),
            accuracy,
            from + every * index,
            speed?.div(3.6),
            direction = directions.getOrElse(index) { 0.0 },
            directionAccuracy = directionAccuracy,
            isPretended = isPretended,
        )
    }

    private fun find(
        fixes: List<Fix>,
        settings: Map<String, String> = emptyMap(),
    ): List<SuddenMove> {
        val finder = SuddenMoveFinder(MoveRules.from(builtInSettings(settings)))
        return fixes.mapNotNull(finder::take)
    }

    private fun kinds(fixes: List<Fix>) = find(fixes).map { it.kind }

    @Test
    fun a_hard_brake_makes_one_mark_where_the_rider_slowed() {
        val fixes = fixes(50.0, 50.0, 28.0, 8.0, 0.0, 0.0)
        assertEquals(listOf(SuddenMove(MoveKind.Braking, fixes[2].place, 0.0)), find(fixes))
    }

    @Test
    fun normal_braking_and_slow_riding_make_none() {
        assertEquals(emptyList(), kinds(fixes(50.0, 41.0, 32.0, 23.0, 14.0, 5.0, 0.0)))
        assertEquals(emptyList(), kinds(fixes(24.0, 2.0, 0.0, 0.0)))
    }

    @Test
    fun a_hole_or_a_dropped_phone_that_keeps_its_speed_makes_none() =
        assertEquals(emptyList(), kinds(fixes(45.0, 45.0, 44.0, 45.0, 46.0)))

    @Test
    fun one_wrong_speed_makes_none() {
        assertEquals(emptyList(), kinds(fixes(45.0, 0.0, 45.0, 45.0)))
        assertEquals(emptyList(), kinds(fixes(45.0, null, 10.0, 10.0)))
    }

    @Test
    fun a_swerve_goes_to_one_side_and_back() {
        val speeds = arrayOf<Double?>(45.0, 45.0, 45.0, 45.0)
        assertEquals(listOf(MoveKind.Swerving), kinds(fixes(*speeds, directions = listOf(350.0, 12.0, 350.0, 350.0))))
        assertEquals(emptyList(), kinds(fixes(*speeds, directions = listOf(0.0, 25.0, 50.0, 75.0))))
        assertEquals(emptyList(), kinds(fixes(*speeds, directions = listOf(0.0, 6.0, 0.0, 6.0))))
        assertEquals(emptyList(), kinds(fixes(*speeds, directions = listOf(0.0, null, 25.0, null))))
        assertEquals(
            emptyList(),
            kinds(fixes(*speeds, directions = listOf(350.0, 12.0, 350.0, 350.0), directionAccuracy = 40.0)),
        )
        assertEquals(
            emptyList(),
            kinds(fixes(20.0, 20.0, 20.0, directions = listOf(350.0, 30.0, 350.0))),
        )
    }

    @Test
    fun a_turn_and_a_much_later_turn_back_are_no_swerve() =
        assertEquals(
            emptyList(),
            kinds(
                fixes(
                    *Array(8) { 45.0 },
                    directions = listOf(0.0, 25.0, 25.0, 25.0, 25.0, 25.0, 25.0, 0.0),
                ),
            ),
        )

    @Test
    fun a_bad_or_pretended_place_and_a_gap_make_none() {
        val speeds = arrayOf<Double?>(50.0, 28.0, 8.0, 0.0)
        assertEquals(emptyList(), kinds(fixes(*speeds, accuracy = 60.0)))
        assertEquals(emptyList(), kinds(fixes(*speeds, isPretended = true)))
        assertEquals(emptyList(), kinds(fixes(*speeds, every = 5.seconds)))
    }

    @Test
    fun places_that_come_too_fast_or_twice_are_skipped() {
        val slowing = fixes(50.0, 28.0, 8.0, 0.0)
        val extra = slowing.flatMap { listOf(it, it, it.copy(at = it.at + Duration.parse("100ms"))) }
        assertEquals(listOf(MoveKind.Braking), kinds(extra))
    }

    @Test
    fun a_second_move_counts_only_after_the_quiet_time() {
        val first = fixes(50.0, 28.0, 8.0, 0.0)
        val soon = fixes(50.0, 28.0, 8.0, 0.0, from = 108.seconds)
        val later = fixes(50.0, 28.0, 8.0, 0.0, from = 130.seconds)
        assertEquals(1, find(first + soon).size)
        assertEquals(2, find(first + soon + later).size)
        assertEquals(2, find(first + soon, mapOf("moves.quiet_seconds" to "5")).size)
    }

    private fun agree(isYes: Boolean = true) =
        answers.give(Agreement(SUDDEN_MOVES, AgreementKind.Consent, 1), isYes, "en")

    private fun open(
        session: Session = Session(safe, server),
        settings: Map<String, String> = emptyMap(),
    ) = SuddenMoves(storage, session, answers, MutableStateFlow(builtInSettings(settings)), 10, 7, clock)

    private fun SuddenMoves.brake() {
        begin()
        fixes(50.0, 28.0, 8.0, 0.0).forEach { take(it.copy(direction = 359.8)) }
    }

    private fun TestScope.send(moves: SuddenMoves) {
        backgroundScope.launch { moves.keepSent() }
        runCurrent()
    }

    @Test
    fun a_mark_holds_only_the_place_the_direction_and_the_hour() =
        runTest {
            agree()
            val moves = open(Session(safe, server).also { it.signIn(emptyMap()) })
            moves.brake()
            send(moves)

            val mark = received.single()
            assertEquals(
                SuddenMoveMark(mark.id, MoveKind.Braking, start.moved(0.0, 10.0), 0, Replay.noon),
                mark,
            )
            assertEquals(0, moves.waiting.value.all.size)
        }

    @Test
    fun the_server_understands_what_is_sent() {
        val mark =
            SuddenMoveMark(
                "0192f0c1-7a00-7000-8000-000000000001",
                MoveKind.Swerving,
                start,
                359,
                Instant.parse("2026-12-28T06:00:00Z"),
            )
        assertEquals(
            tolerantJson.parseToJsonElement(phoneSamples.getValue("sudden-move")),
            tolerantJson.encodeToJsonElement(SuddenMoveMark.serializer(), mark),
        )
    }

    @Test
    fun without_a_yes_a_ride_or_the_setting_nothing_is_kept() {
        open().also { it.brake() }.also { assertEquals(0, it.waiting.value.all.size) }
        agree(isYes = false)
        open().also { it.brake() }.also { assertEquals(0, it.waiting.value.all.size) }
        agree()
        val off = open(settings = mapOf("moves.are_marked" to "false"))
        off.brake()
        assertEquals(0, off.waiting.value.all.size)
        val ended = open()
        ended.begin()
        ended.finish()
        fixes(50.0, 28.0, 8.0, 0.0).forEach(ended::take)
        assertEquals(0, ended.waiting.value.all.size)
    }

    @Test
    fun a_yes_that_is_taken_back_deletes_what_waits() =
        runTest {
            agree()
            val moves = open()
            moves.brake()
            send(moves)
            assertEquals(
                1,
                open()
                    .waiting.value.all.size,
            )

            agree(isYes = false)
            runCurrent()
            assertEquals(
                0,
                open()
                    .waiting.value.all.size,
            )
            assertEquals(0, received.size)
        }

    @Test
    fun a_mark_waits_for_the_internet_and_goes_away_when_it_is_refused_or_old() =
        runTest {
            agree()
            isOnline = false
            val moves = open(Session(safe, server).also { it.signIn(emptyMap()) })
            moves.brake()
            send(moves)
            assertEquals(1, moves.waiting.value.all.size)

            isOnline = true
            status = HttpStatusCode.UnprocessableEntity
            advanceTimeBy(1.minutes)
            assertEquals(1, received.size)
            assertEquals(0, moves.waiting.value.all.size)

            val old = open()
            old.brake()
            passed = 9.days
            send(old)
            assertEquals(0, old.waiting.value.all.size)
        }
}
