package platform.app

import io.ktor.client.engine.mock.toByteArray
import io.ktor.client.statement.bodyAsText
import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.cancelAndJoin
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import platform.app.connection.Install
import platform.app.connection.PhoneSystem
import platform.app.connection.Problem
import platform.app.connection.RandomBytes
import platform.app.connection.Server
import platform.app.connection.ServerRefusal
import platform.app.connection.read
import platform.app.files.BuiltInFiles
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import platform.app.texts.readTexts
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertNotEquals
import kotlin.test.assertTrue

@OptIn(ExperimentalCoroutinesApi::class)
class ConnectionTest : ScreenTest() {
    private var filled = 0
    private val random = RandomBytes { count -> ByteArray(count) { filled.toByte() }.also { filled++ } }

    private fun install(
        server: Server,
        storage: Storage = MemoryStorage(),
        version: String = sampleApp.version,
    ) = Install(storage, random, server, sampleApp.copy(version = version), PhoneSystem.IPhone)

    @Test
    fun a_request_names_the_app_and_goes_to_the_service() =
        runTest {
            val server =
                fakeServer {
                    assertEquals("https://server.example/api/accounts/a/b", it.url.toString())
                    assertEquals("android", it.headers["App-System"])
                    assertEquals("1.2.3", it.headers["App-Version"])
                    json("yes")
                }

            assertEquals("yes", server.send("accounts", "a/b").bodyAsText())
        }

    @Test
    fun a_refusal_carries_the_problems_with_their_words() =
        runTest {
            val server =
                fakeServer {
                    json(
                        """{ "errors": [{ "code": "request.update_app", "details": { "lowest": "2.0.0" } }] }""",
                        HttpStatusCode.UpgradeRequired,
                    )
                }

            val refusal = assertFailsWith<ServerRefusal> { server.send("accounts", "a") }

            assertEquals(426, refusal.status)
            assertFalse(refusal.isOffline)
            assertTrue(server.isConnected.value)
            assertEquals("request.update_app", refusal.problems.single().code)
        }

    @Test
    fun a_refusal_that_cannot_be_read_is_an_unexpected_problem() =
        runTest {
            listOf("<html>", "{}", "").forEach { text ->
                val server = fakeServer { json(text, HttpStatusCode.BadGateway) }
                val refusal = assertFailsWith<ServerRefusal> { server.send("accounts", "a") }
                assertEquals(listOf(Problem(Problem.UNEXPECTED)), refusal.problems)
            }
        }

    @Test
    fun an_answer_that_is_not_ours_is_an_unexpected_problem() =
        runTest {
            val server = fakeServer { json("<html>Sign in to this Wi-Fi</html>") }
            val refusal = assertFailsWith<ServerRefusal> { server.send("accounts", "a").read<Map<String, String>>() }
            assertEquals(Problem.UNEXPECTED, refusal.problems.single().code)
        }

    @Test
    fun a_lost_connection_is_noticed_and_so_is_its_return() =
        runTest {
            var works = false
            val server = fakeServer { if (works) json("{}") else throw IOException("lost") }

            val refusal = assertFailsWith<ServerRefusal> { server.send("accounts", "a") }
            assertTrue(refusal.isOffline)
            assertFalse(server.isConnected.value)

            works = true
            server.send("accounts", "a")
            assertTrue(server.isConnected.value)
        }

    @Test
    fun an_answer_that_never_comes_ends_as_no_connection() =
        runTest {
            val server = fakeServer { awaitCancellation() }
            assertTrue(assertFailsWith<ServerRefusal> { server.send("accounts", "a") }.isOffline)
        }

    @Test
    fun leaving_a_page_does_not_look_like_a_lost_connection() =
        runTest {
            val server = fakeServer { awaitCancellation() }
            var stopped = false
            val work =
                launch {
                    try {
                        server.send("accounts", "a")
                    } catch (reason: CancellationException) {
                        stopped = true
                        throw reason
                    }
                }
            runCurrent()

            work.cancelAndJoin()

            assertTrue(stopped)
            assertTrue(server.isConnected.value)
        }

    @Test
    fun only_a_server_on_this_device_may_go_without_https() {
        fakeServer(sampleApp.copy(server = "http://localhost:8080")) { json("{}") }
        assertFailsWith<IllegalArgumentException> {
            fakeServer(sampleApp.copy(server = "http://server.example")) { json("{}") }
        }
    }

    @Test
    fun a_known_problem_has_its_own_words_and_others_a_general_one() =
        runTest {
            val texts = BuiltInFiles.readTexts()
            assertEquals(texts.write(Problem.NO_CONNECTION), Problem(Problem.NO_CONNECTION).explain(texts))
            assertEquals(texts.write(Problem.UNEXPECTED), Problem("never.heard").explain(texts))
        }

    @Test
    fun a_phone_registers_once_even_when_asked_twice_at_the_same_time() =
        runTest {
            val sent = mutableListOf<String>()
            val server =
                fakeServer {
                    sent += it.body.toByteArray().decodeToString()
                    json("""{ "phoneId": "p1" }""")
                }
            val storage = MemoryStorage()
            val install = install(server, storage)

            val proofs = List(2) { async { install.readProof() } }.awaitAll()

            assertEquals("p1", proofs.toSet().single().phoneId)
            assertEquals(proofs.first(), install(server, storage).readProof())
            assertEquals(1, sent.size)
            assertTrue(""""system":"IPhone"""" in sent.single())
            assertTrue("\"secret\":\"${proofs.first().secret}\"" in sent.single())
        }

    @Test
    fun a_registration_lost_halfway_uses_the_same_id_again() =
        runTest {
            val sent = mutableListOf<String>()
            val server =
                fakeServer {
                    sent += it.body.toByteArray().decodeToString()
                    if (sent.size == 1) throw IOException("lost")
                    json("""{ "phoneId": "p1" }""")
                }
            val storage = MemoryStorage()

            assertFailsWith<ServerRefusal> { install(server, storage).readProof() }
            install(server, storage).readProof()

            assertEquals(1, sent.toSet().size)
        }

    @Test
    fun an_updated_app_and_a_forgotten_phone_register_again() =
        runTest {
            var count = 0
            val server = fakeServer { json("""{ "phoneId": "p${++count}" }""") }
            val storage = MemoryStorage()
            install(server, storage).readProof()

            val updated = install(server, storage, "1.3.0")
            assertEquals("p2", updated.readProof().phoneId)
            assertEquals("p2", updated.readProof().phoneId)

            var uses = 0
            val used =
                updated.withPhone {
                    if (++uses == 1) throw ServerRefusal(401, listOf(Problem("phones.not_recognised")))
                    it.phoneId
                }
            assertEquals("p3", used)
            assertFailsWith<ServerRefusal> { updated.withPhone { throw ServerRefusal(500, emptyList()) } }
            assertEquals("p3", updated.readProof().phoneId)
        }

    @Test
    fun a_taken_id_is_replaced_once() =
        runTest {
            var refusals = 1
            val server =
                fakeServer {
                    if (refusals-- > 0) {
                        json("""{ "errors": [{ "code": "phones.install_id_in_use" }] }""", HttpStatusCode.Conflict)
                    } else {
                        json("""{ "phoneId": "p1" }""")
                    }
                }
            assertEquals("p1", install(server).readProof().phoneId)

            refusals = 2
            assertFailsWith<ServerRefusal> { install(server).readProof() }
        }

    @Test
    fun another_refusal_keeps_the_id() =
        runTest {
            val storage = MemoryStorage()
            val server = fakeServer { json("{}", HttpStatusCode.InternalServerError) }
            val install = install(server, storage)
            assertFailsWith<ServerRefusal> { install.readProof() }
            val before = storage.read("install")
            assertFailsWith<ServerRefusal> { install.readProof() }
            assertEquals(before, storage.read("install"))
        }

    @Test
    fun damaged_details_become_a_new_phone() =
        runTest {
            val server = fakeServer { json("""{ "phoneId": "p1" }""") }
            val storage = MemoryStorage()
            val first = install(server, storage).readProof()
            storage.write("install", "{ broken")
            assertNotEquals(first.secret, install(server, storage).readProof().secret)
        }
}
