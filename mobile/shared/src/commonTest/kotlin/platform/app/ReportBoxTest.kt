package platform.app

import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import kotlinx.io.buffered
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.files.SystemTemporaryDirectory
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import platform.app.account.OwnAge
import platform.app.account.Session
import platform.app.connection.Install
import platform.app.connection.Network
import platform.app.connection.NetworkWatch
import platform.app.connection.PhoneSystem
import platform.app.files.tolerantJson
import platform.app.holemap.Place
import platform.app.reporting.DangerReport
import platform.app.reporting.FileSender
import platform.app.reporting.HoleVisit
import platform.app.reporting.LaterSending
import platform.app.reporting.ReportBox
import platform.app.reporting.SendRules
import platform.app.reporting.ShotFolder
import platform.app.reporting.ShotKind
import platform.app.reporting.VisitResult
import platform.app.reporting.readFileId
import platform.app.settings.Preferences
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertContentEquals
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.hours
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant
import kotlin.uuid.Uuid

@OptIn(ExperimentalCoroutinesApi::class)
class ReportBoxTest : ScreenTest() {
    private class FullStorage(
        private val own: Storage = MemoryStorage(),
    ) : Storage by own {
        var isFull = false

        override fun write(
            name: String,
            value: String?,
        ) {
            if (isFull) throw IOException("full")
            own.write(name, value)
        }
    }

    private val storage = FullStorage()
    private val evidence = FakeEvidence()
    private val server = fakeServer(answer = evidence.answer)
    private val session = Session(MemoryStorage(), server)
    private val age =
        OwnAge(session, server, Install(MemoryStorage(), { ByteArray(it) }, server, sampleApp, PhoneSystem.Android))
    private val folder = Path(SystemTemporaryDirectory, Uuid.random().toString())
    private val shots = ShotFolder(folder)
    private val network = MutableStateFlow(Network.Free)
    private val preferences = MutableStateFlow(Preferences())
    private val asks = mutableListOf<Boolean?>()
    private val seenAt = Instant.parse("2027-01-01T00:00:00Z")
    private var now = seenAt

    @AfterTest
    fun clean() {
        shots.keepOnly(emptySet())
        SystemFileSystem.delete(folder, mustExist = false)
    }

    private fun shoot(content: String = "a picture"): String =
        shots.reserve(ShotKind.Picture).also { name ->
            SystemFileSystem.sink(shots.find(name)).buffered().use { it.write(content.encodeToByteArray()) }
        }

    private fun report(vararg files: String) =
        DangerReport(
            Uuid.random().toString(),
            "pothole",
            Place(23.8, 90.4),
            5.0,
            direction = 90,
            seenAt = seenAt,
            files = files.toList(),
        )

    private fun open() =
        ReportBox(
            storage,
            session,
            FileSender(session, shots, age, 180),
            age,
            shots,
            object : NetworkWatch {
                override val state = network
            },
            preferences,
            object : LaterSending {
                override fun ask(onFreeNetworkOnly: Boolean) {
                    asks += onFreeNetworkOnly
                }

                override fun rest() {
                    asks += null
                }
            },
            SendRules(retrySeconds = 10, oldestDays = 14) { 4 },
        ) { now }

    private suspend fun signIn() = session.signIn(mapOf("grant_type" to "phone_code"))

    private fun TestScope.send(box: ReportBox): Job = backgroundScope.launch { box.keepSent() }.also { runCurrent() }

    private fun ReportBox.isEmpty() = isDone && open().isDone

    @Test
    fun reports_wait_for_an_account_and_then_go_in_order() =
        runTest {
            val box = open()
            val sent = List(2) { report().also(box::add) }
            send(box)
            assertTrue(evidence.reports.isEmpty())
            assertEquals(null, asks.last())

            signIn()
            runCurrent()
            assertEquals(sent.map { it.id }, evidence.reports.keys.toList())
            assertTrue(box.isEmpty())
            assertEquals(null, asks.last())
            assertTrue(box.state.value.isResting)
        }

    @Test
    fun the_report_goes_first_and_its_files_follow_in_parts() =
        runTest {
            signIn()
            val name = shoot("a picture")
            val box = open()
            box.add(report(name))
            send(box)

            assertContentEquals("a picture".encodeToByteArray(), evidence.finished.getValue(readFileId(name)))
            assertTrue("\"files\":[\"${readFileId(name)}\"]" in evidence.reports.values.single())
            assertTrue(evidence.asked.indexOf("evidence/reports") < evidence.asked.indexOf("evidence/uploads"))
            assertEquals(3, evidence.asked.count { "/parts/" in it })
            assertFalse(shots.has(name))
            assertTrue(box.isEmpty())
        }

    @Test
    fun files_wait_for_wifi_unless_the_rider_chose_mobile_data() =
        runTest {
            signIn()
            network.value = Network.Paid
            val box = open()
            box.add(report(shoot()))
            send(box)
            assertEquals(1, evidence.reports.size)
            assertTrue(evidence.finished.isEmpty())
            assertEquals(
                1,
                open()
                    .waiting.value.files.size,
            )
            assertEquals(listOf(false, true), asks.takeLast(2))

            preferences.value = Preferences(filesOnMobile = true)
            runCurrent()
            assertEquals(1, evidence.finished.size)
        }

    @Test
    fun nothing_is_tried_without_a_network() =
        runTest {
            signIn()
            evidence.asked.clear()
            network.value = Network.None
            val box = open()
            box.add(report())
            send(box)
            advanceTimeBy(1.hours)
            assertTrue(evidence.asked.isEmpty())

            network.value = Network.Paid
            runCurrent()
            assertTrue(box.isEmpty())
        }

    @Test
    fun a_broken_upload_goes_on_where_it_stopped_after_the_app_was_closed() =
        runTest {
            signIn()
            val name = shoot("a picture")
            evidence.refuse(".*/parts/3", "request.unexpected", HttpStatusCode.InternalServerError)
            val first = open()
            first.add(report(name))
            val job = send(first)
            assertTrue(first.state.value.isResting)
            job.cancel()
            runCurrent()
            evidence.asked.clear()

            val next = open()
            send(next)
            assertEquals(
                listOf("evidence/uploads/${readFileId(name)}/parts/3"),
                evidence.asked.filter { "/parts/" in it },
            )
            assertTrue(next.isEmpty())
            assertEquals(1, evidence.reports.size)
        }

    @Test
    fun a_bad_connection_is_tried_less_and_less_often() =
        runTest {
            signIn()
            evidence.isOnline = false
            val box = open()
            box.add(report())
            send(box)
            advanceTimeBy(29.seconds)
            evidence.isOnline = true
            assertTrue(evidence.reports.isEmpty())
            advanceTimeBy(2.seconds)
            assertTrue(box.isEmpty())
        }

    @Test
    fun a_full_phone_keeps_the_report_until_it_is_sent_once() =
        runTest {
            storage.isFull = true
            val box = open()
            box.add(report())
            assertFalse(box.isSaved.value)
            signIn()
            send(box)
            assertEquals(1, evidence.reports.size)
            assertTrue(box.isDone)

            storage.isFull = false
            box.add(report())
            assertTrue(box.isSaved.value)
        }

    @Test
    fun a_report_the_server_never_takes_is_dropped_with_its_files() =
        runTest {
            signIn()
            val name = shoot()
            evidence.refuse("evidence/reports", "reports.wrong_time", HttpStatusCode.BadRequest, """{ "days": 14 }""")
            val box = open()
            box.add(report(name))
            send(box)
            assertTrue(box.isEmpty())
            assertFalse(shots.has(name))
            assertEquals(
                "reports.wrong_time",
                box.problems.value
                    .single()
                    .code,
            )

            box.add(report())
            assertTrue(box.problems.value.isEmpty())
        }

    @Test
    fun files_wait_for_the_birth_date_and_the_guardian() =
        runTest {
            signIn()
            evidence.age = """{ "stated": false }"""
            val box = open()
            box.add(report(shoot()))
            send(box)
            assertEquals(
                "uploads.age_needed",
                box.state.value.hold
                    ?.code,
            )
            assertTrue(box.state.value.needsPerson)

            evidence.age = """{ "stated": true, "needsGuardian": true }"""
            age.read()
            runCurrent()
            assertEquals(
                "uploads.age_needed",
                box.state.value.hold
                    ?.code,
            )
            assertTrue(evidence.finished.isEmpty())

            evidence.age = """{ "stated": true }"""
            age.read()
            runCurrent()
            assertTrue(box.isEmpty())
        }

    @Test
    fun files_of_somebody_without_a_number_wait_and_say_why() =
        runTest {
            signIn()
            evidence.refuse("evidence/uploads", "uploads.number_needed", HttpStatusCode.Forbidden)
            val box = open()
            box.add(report(shoot()))
            send(box)
            assertEquals(
                "uploads.number_needed",
                box.state.value.hold
                    ?.code,
            )
            advanceTimeBy(1.hours)
            assertTrue(box.isEmpty())
        }

    @Test
    fun a_server_that_has_not_heard_of_the_age_yet_is_asked_again() =
        runTest {
            signIn()
            evidence.refuse("evidence/uploads", "uploads.age_needed", HttpStatusCode.Forbidden)
            val box = open()
            box.add(report(shoot()))
            send(box)
            assertFalse(box.isDone)
            advanceTimeBy(11.seconds)
            assertTrue(box.isEmpty())
        }

    @Test
    fun a_daily_limit_waits_for_its_hours() =
        runTest {
            signIn()
            val details = """{ "limit": 20, "hours": 3 }"""
            evidence.refuse("evidence/uploads", "uploads.too_many", HttpStatusCode.TooManyRequests, details)
            val box = open()
            box.add(report(shoot()))
            send(box)
            assertEquals(
                "uploads.too_many",
                box.state.value.hold
                    ?.code,
            )
            advanceTimeBy(2.hours)
            assertFalse(box.isDone)
            advanceTimeBy(1.hours + 1.seconds)
            assertTrue(box.isEmpty())
        }

    @Test
    fun during_a_suspension_reports_wait_and_go_afterwards() =
        runTest {
            signIn()
            val details = """{ "hours": 5 }"""
            evidence.refuse("evidence/reports", "misuse.suspended", HttpStatusCode.TooManyRequests, details)
            val box = open()
            box.add(report())
            send(box)
            assertEquals(
                "misuse.suspended",
                box.state.value.hold
                    ?.code,
            )
            advanceTimeBy(4.hours)
            assertFalse(box.isDone)
            advanceTimeBy(1.hours + 1.seconds)
            assertTrue(box.isEmpty())
            assertEquals(1, evidence.reports.size)
        }

    @Test
    fun a_blocked_rider_sends_nothing_and_sees_why() =
        runTest {
            signIn()
            evidence.refuse("evidence/reports", "misuse.blocked", HttpStatusCode.Forbidden)
            val box = open()
            box.add(report(shoot()))
            send(box)
            assertTrue(box.isEmpty())
            assertTrue(evidence.reports.isEmpty())
            assertEquals(listOf("misuse.blocked"), box.problems.value.map { it.code })
        }

    @Test
    fun a_visit_goes_its_own_way_and_its_photo_follows() =
        runTest {
            signIn()
            val name = shoot()
            val box = open()
            val visit = report(name).copy(visit = HoleVisit("hole", VisitResult.Repaired))
            box.add(visit)
            send(box)
            assertTrue(box.isEmpty())
            assertTrue(evidence.reports.isEmpty())
            val sent = tolerantJson.parseToJsonElement(evidence.visits.getValue(visit.id)).jsonObject
            assertEquals(
                setOf("id", "holeId", "result", "place", "accuracyMetres", "pretended", "seenAt", "files"),
                sent.keys,
            )
            assertEquals(
                listOf("hole", "Repaired"),
                listOf("holeId", "result").map { sent.getValue(it).jsonPrimitive.content },
            )
            assertEquals(1, evidence.finished.size)
        }

    @Test
    fun a_visit_of_someone_who_left_the_team_never_blocks_the_next_report() =
        runTest {
            signIn()
            evidence.refuse("evidence/visits", "request.not_allowed", HttpStatusCode.Forbidden)
            val box = open()
            box.add(report(shoot()).copy(visit = HoleVisit("hole", VisitResult.Found)))
            box.add(report())
            send(box)
            assertTrue(box.isEmpty())
            assertEquals(1, evidence.reports.size)
            assertTrue(evidence.visits.isEmpty())
        }

    @Test
    fun a_block_during_an_upload_drops_the_file() =
        runTest {
            signIn()
            evidence.refuse("evidence/uploads/finish", "misuse.blocked", HttpStatusCode.Forbidden)
            val box = open()
            box.add(report(shoot()))
            send(box)
            assertTrue(box.isEmpty())
            assertTrue(evidence.finished.isEmpty())
            assertEquals(listOf("misuse.blocked"), box.problems.value.map { it.code })
        }

    @Test
    fun a_file_sent_before_counts_as_sent_and_a_wrong_one_is_dropped() =
        runTest {
            signIn()
            evidence.refuse("evidence/uploads", "uploads.sent_before", HttpStatusCode.Conflict)
            evidence.refuse(
                "evidence/uploads",
                "uploads.too_large",
                HttpStatusCode.BadRequest,
                """{ "megabytes": 20 }""",
            )
            val box = open()
            box.add(report(shoot("one"), shoot("two")))
            send(box)
            assertTrue(box.isEmpty())
            assertEquals(listOf("uploads.too_large"), box.problems.value.map { it.code })
            assertTrue(evidence.finished.isEmpty())
        }

    @Test
    fun an_upload_the_server_already_gave_up_is_explained() =
        runTest {
            signIn()
            val name = shoot()
            evidence.refuse(".*/finish", "request.unexpected", HttpStatusCode.InternalServerError)
            val box = open()
            box.add(report(name))
            send(box)
            evidence.setState(readFileId(name), "Deleted")
            advanceTimeBy(11.seconds)
            assertTrue(box.isEmpty())
            assertEquals(
                "app.file_too_late",
                box.problems.value
                    .single()
                    .code,
            )
        }

    @Test
    fun old_files_lost_files_and_files_of_another_person_are_not_sent() =
        runTest {
            signIn()
            network.value = Network.Paid
            val lost = shoot("lost")
            val box = open()
            box.add(report(shoot("old"), lost))
            val job = send(box)
            job.cancel()
            shots.delete(lost)
            evidence.account = "a2"
            session.readAccount()
            network.value = Network.Free
            box.add(report(shoot("new")))
            send(box)
            assertEquals(listOf("new"), evidence.finished.values.map { it.decodeToString() })

            now = seenAt + 15.days
            box.add(report(shoot("too old")))
            runCurrent()
            assertEquals(1, evidence.finished.size)
            assertTrue(box.isEmpty())
        }

    @Test
    fun files_of_a_form_that_was_left_are_cleaned() {
        val left = shoot()
        val used = shoot()
        open().add(report(used))
        assertFalse(shots.has(left))
        assertTrue(shots.has(used))
    }
}
