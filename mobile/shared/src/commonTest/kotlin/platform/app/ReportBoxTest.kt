package platform.app

import io.ktor.client.engine.mock.toByteArray
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.http.encodedPath
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.account.Session
import platform.app.holemap.Place
import platform.app.reporting.DangerReport
import platform.app.reporting.ReportBox
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

@OptIn(ExperimentalCoroutinesApi::class)
class ReportBoxTest : ScreenTest() {
    private val storage = MemoryStorage()
    private val safe = MemoryStorage()
    private val received = mutableListOf<String>()
    private val signedAs = mutableListOf<String?>()
    private var isOnline = true
    private var status = HttpStatusCode.OK
    private val session =
        Session(
            safe,
            fakeServer { request ->
                if (!isOnline) throw IOException("off")

                if (request.url.encodedPath.endsWith("connect/token")) {
                    json("""{ "access_token": "a", "refresh_token": "r" }""")
                } else {
                    assertEquals("/api/evidence/reports", request.url.encodedPath)
                    received += request.body.toByteArray().decodeToString()
                    signedAs += request.headers[HttpHeaders.Authorization]
                    json("""{ "errors": [{ "code": "reports.wrong_time", "details": { "days": 14 } }] }""", status)
                }
            },
        )

    private fun report(id: String) =
        DangerReport(id, "pothole", Place(23.8, 90.4), 5.0, 90, seenAt = Instant.parse("2027-01-01T00:00:00Z"))

    private fun open() = ReportBox(storage, session) { 10 }

    private fun TestScope.send(box: ReportBox) {
        backgroundScope.launch { box.keepSent() }
        runCurrent()
    }

    @Test
    fun reports_wait_for_an_account_and_then_go_one_by_one() =
        runTest {
            val box = open()
            box.add(report("one"))
            box.add(report("two"))
            send(box)
            assertTrue(received.isEmpty())

            session.signIn(mapOf("grant_type" to "phone_code"))
            runCurrent()
            assertEquals(listOf("one", "two"), received.map { it.substringAfter("\"id\":\"").substringBefore('"') })
            assertEquals("Bearer a", signedAs.first())
            assertTrue(box.waiting.value.isEmpty())
            assertTrue(open().waiting.value.isEmpty())
        }

    @Test
    fun a_report_made_offline_goes_when_the_internet_returns() =
        runTest {
            session.signIn(emptyMap())
            isOnline = false
            val box = open()
            box.add(report("one"))
            send(box)
            advanceTimeBy(15.seconds)
            assertEquals(1, open().waiting.value.size)

            isOnline = true
            advanceTimeBy(10.seconds)
            assertEquals(1, received.size)
            assertTrue(box.waiting.value.isEmpty())
        }

    @Test
    fun a_report_the_server_never_takes_is_dropped_and_explained() =
        runTest {
            session.signIn(emptyMap())
            status = HttpStatusCode.BadRequest
            val box = open()
            box.add(report("one"))
            send(box)
            assertTrue(box.waiting.value.isEmpty())
            assertEquals(
                "reports.wrong_time",
                box.problems.value
                    .single()
                    .code,
            )

            status = HttpStatusCode.OK
            box.add(report("two"))
            runCurrent()
            assertTrue(box.problems.value.isEmpty())
        }

    @Test
    fun a_busy_server_gets_the_report_again_later() =
        runTest {
            session.signIn(emptyMap())
            status = HttpStatusCode.TooManyRequests
            val box = open()
            box.add(report("one"))
            send(box)
            assertEquals(1, box.waiting.value.size)

            status = HttpStatusCode.OK
            advanceTimeBy(11.seconds)
            assertTrue(box.waiting.value.isEmpty())
            assertEquals(2, received.size)
        }
}
