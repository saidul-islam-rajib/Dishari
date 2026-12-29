package platform.app

import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.buffered
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.files.SystemTemporaryDirectory
import kotlinx.io.writeString
import platform.app.account.OwnAge
import platform.app.account.Session
import platform.app.collecting.BumpRules
import platform.app.collecting.RideBox
import platform.app.collecting.RideShelf
import platform.app.collecting.SentRide
import platform.app.connection.Install
import platform.app.connection.Network
import platform.app.connection.NetworkWatch
import platform.app.connection.PhoneSystem
import platform.app.files.tolerantJson
import platform.app.holemap.Place
import platform.app.reporting.FileSender
import platform.app.reporting.LaterSending
import platform.app.reporting.SendRules
import platform.app.reporting.SharedLater
import platform.app.reporting.ShotFolder
import platform.app.riding.Fix
import platform.app.storage.MemoryStorage
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds
import kotlin.uuid.Uuid

@OptIn(ExperimentalCoroutinesApi::class)
class RideBoxTest : ScreenTest() {
    private val evidence = FakeEvidence()
    private val server = fakeServer(answer = evidence.answer)
    private val session = Session(MemoryStorage(), server)
    private val age =
        OwnAge(session, server, Install(MemoryStorage(), { ByteArray(it) }, server, sampleApp, PhoneSystem.Android))
    private val folder = Path(SystemTemporaryDirectory, "rides-${Uuid.random()}")
    private val shelf = RideShelf(folder)
    private val network = MutableStateFlow(Network.Free)
    private val asks = mutableListOf<Boolean?>()
    private val later =
        object : LaterSending {
            override fun ask(onFreeNetworkOnly: Boolean) {
                asks += onFreeNetworkOnly
            }

            override fun rest() {
                asks += null
            }
        }
    private var now = Replay.noon + 20.minutes
    private var partBytes = 4

    @AfterTest
    fun clean() {
        shelf.finished().forEach { shelf.remove(it.id) }
        SystemFileSystem.delete(folder, mustExist = false)
    }

    private fun record(
        videos: List<String> = listOf("first video", "second"),
        ending: String = "mp4",
        owner: String? = "a1",
        startedAfter: Int = 0,
    ): String {
        val book =
            shelf.begin(Replay.noon + startedAfter.minutes, 0.seconds, BumpRules.from(builtInSettings()), owner)
        val motions = DrawnRoad(from = 0.seconds).hole(8.seconds).samples(12.seconds)
        (0..12).forEach { second ->
            shelf.take(Fix(Place(23.8, 90.4).moved(0.0, second * 10.0), 4.0, second.seconds, 10.0, direction = 359.7))
            motions.filter { it.at >= second.seconds && it.at < second.seconds + 1.seconds }.forEach(book::take)
        }
        videos.forEachIndexed { index, content ->
            val path = book.nameNextPart(ending)
            book.startPart(path, (index * 6).seconds)
            SystemFileSystem.sink(path).buffered().use { it.writeString(content) }
            book.endPart(path, (index * 6 + 5).seconds)
        }
        shelf.end(Replay.noon + startedAfter.minutes + 12.seconds)
        return book.notes.id
    }

    private fun open() =
        RideBox(
            shelf,
            session,
            FileSender(session, ShotFolder(folder), age, 180),
            age,
            object : NetworkWatch {
                override val state = network
            },
            later,
            SendRules(retrySeconds = 10, oldestDays = 14) { partBytes },
        ) { now }.also { it.look() }

    private suspend fun signIn() = session.signIn(mapOf("grant_type" to "phone_code"))

    private fun TestScope.send(box: RideBox = open()): RideBox {
        backgroundScope.launch { box.keepSent() }
        runCurrent()
        return box
    }

    private fun readSent(id: String) = tolerantJson.decodeFromString<SentRide>(evidence.rides.getValue(id))

    @Test
    fun a_ride_goes_with_its_route_bumps_and_videos_and_then_leaves_the_phone() =
        runTest {
            signIn()
            val id = record()
            val parts = shelf.finished().single().parts
            val box = send()

            val sent = readSent(id)
            assertEquals(now, sent.phoneTime)
            assertEquals(Replay.noon to Replay.noon + 12.seconds, sent.startedAt to sent.endedAt)
            assertEquals(parts.map { it.id }, sent.parts.map { it.uploadId })
            assertEquals(listOf(0L to 5000L, 6000L to 11_000L), sent.parts.map { it.startedMs to it.endedMs })
            assertEquals(13, sent.points.size)
            assertEquals(Triple(1000L, 10.0, 360), sent.points[1].run { Triple(atMs, speed, direction) })
            assertTrue(sent.bumps.single().startsDown)
            assertEquals(
                listOf("first video", "second"),
                parts.map { evidence.finished.getValue(it.id).decodeToString() },
            )
            assertTrue(box.isDone)
            assertFalse(SystemFileSystem.exists(Path(folder, id)))
            assertEquals(null, asks.last())
        }

    @Test
    fun rides_wait_for_an_account_and_a_free_network() =
        runTest {
            record()
            val box = send()
            assertTrue(evidence.rides.isEmpty())
            assertTrue(box.state.value.isResting)
            assertEquals(null, asks.last())

            network.value = Network.Paid
            signIn()
            runCurrent()
            assertTrue(evidence.rides.isEmpty())
            assertEquals(true, asks.last())

            network.value = Network.Free
            runCurrent()
            assertTrue(box.isDone)
        }

    @Test
    fun a_lost_connection_goes_on_with_the_same_parts_and_sends_nothing_twice() =
        runTest {
            signIn()
            val id = record()
            evidence.refuse("evidence/uploads/.*/parts/2", "x", HttpStatusCode.ServiceUnavailable)
            val box = send()
            assertFalse(box.isDone)
            assertEquals(4, shelf.finished().single().partBytes)

            partBytes = 5
            network.value = Network.None
            runCurrent()
            network.value = Network.Free
            runCurrent()
            advanceTimeBy(1.minutes)
            assertTrue(box.isDone)
            assertEquals(1, evidence.asked.count { it == "evidence/rides" })
            assertEquals(setOf(id), evidence.rides.keys)
            assertEquals(2, evidence.finished.size)
        }

    @Test
    fun a_server_that_is_down_is_tried_again() =
        runTest {
            signIn()
            record()
            evidence.refuse("evidence/rides", "x", HttpStatusCode.InternalServerError)
            val box = send()
            assertTrue(box.state.value.isResting)
            advanceTimeBy(1.minutes)
            assertTrue(box.isDone)
        }

    @Test
    fun a_refused_ride_leaves_with_a_reason_and_the_next_one_goes() =
        runTest {
            signIn()
            record()
            evidence.refuse("evidence/rides", "rides.wrong_length", HttpStatusCode.BadRequest)
            val box = send()
            assertEquals(listOf("rides.wrong_length"), box.problems.value.map { it.code })
            assertTrue(box.isDone)

            val next = record(startedAfter = 1)
            box.look()
            runCurrent()
            assertEquals(setOf(next), evidence.rides.keys)
            assertTrue(box.problems.value.isEmpty())
        }

    @Test
    fun a_refused_video_does_not_stop_the_others() =
        runTest {
            signIn()
            record()
            evidence.refuse("evidence/uploads", "uploads.too_large", HttpStatusCode.BadRequest)
            val box = send()
            assertEquals(listOf("uploads.too_large"), box.problems.value.map { it.code })
            assertEquals(listOf("second"), evidence.finished.values.map { it.decodeToString() })
            assertTrue(box.isDone)
        }

    @Test
    fun a_full_day_waits_and_a_missing_age_asks_the_person() =
        runTest {
            signIn()
            record()
            evidence.refuse("evidence/uploads", "uploads.paused", HttpStatusCode.ServiceUnavailable)
            evidence.age = """{ "stated": false, "needsGuardian": false }"""
            val box = send()
            assertTrue(box.state.value.needsPerson)

            evidence.age = """{ "stated": true, "needsGuardian": false }"""
            age.read()
            runCurrent()
            assertEquals(
                "uploads.paused",
                box.state.value.hold
                    ?.code,
            )
            advanceTimeBy(1.minutes)
            assertTrue(box.isDone)
        }

    @Test
    fun rides_of_someone_else_stay_and_old_ones_leave() =
        runTest {
            signIn()
            val other = record(owner = "b2")
            val unknown = record(owner = null, startedAfter = 1)
            session.readAccount()
            val box = send()
            assertEquals(setOf(unknown), evidence.rides.keys)
            assertEquals(listOf(other), box.waiting.value.map { it.id })

            now += 14.days
            box.look()
            assertTrue(box.isDone)
        }

    @Test
    fun a_video_of_an_iphone_goes_as_it_is_and_broken_lines_are_left_out() =
        runTest {
            signIn()
            val id = record(listOf("film"), "mov")
            SystemFileSystem.sink(Path(folder, id, "places.csv")).buffered().use {
                it.writeString("0,23.8,90.4,4.0,,,1\n5,x,90.4,4.0,,,1\n1000,23.8")
            }
            SystemFileSystem.sink(Path(folder, id, "bumps.jsonl")).buffered().use { it.writeString("{") }
            send()
            val sent = readSent(id)
            assertEquals(listOf(null to true), sent.points.map { it.speed to it.pretended })
            assertTrue(sent.bumps.isEmpty())
            assertEquals(
                "film",
                evidence.finished.values
                    .single()
                    .decodeToString(),
            )
        }

    @Test
    fun a_ride_whose_record_is_gone_is_let_go() =
        runTest {
            signIn()
            val id = record()
            SystemFileSystem.delete(Path(folder, id, "places.csv"))
            assertTrue(send().isDone)
            assertTrue(evidence.rides.isEmpty())
        }

    @Test
    fun later_sending_asks_for_the_widest_need() {
        val shared = SharedLater(later)
        val (first, second) = shared.share() to shared.share()
        first.ask(onFreeNetworkOnly = true)
        second.ask(onFreeNetworkOnly = false)
        second.rest()
        first.rest()
        assertEquals(listOf(true, false, true, null), asks)
    }
}
