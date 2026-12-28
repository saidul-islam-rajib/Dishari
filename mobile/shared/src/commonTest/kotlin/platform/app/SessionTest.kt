package platform.app

import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.test.runTest
import platform.app.account.Session
import platform.app.connection.ServerRefusal
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertTrue

class SessionTest {
    private val accounts = FakeAccounts()
    private val storage = MemoryStorage()

    private fun signedIn(): Session {
        storage.write("session", """{ "refresh": "r0" }""")
        return Session(storage, fakeServer(answer = accounts.answer))
    }

    @Test
    fun a_new_long_token_is_saved_at_once() =
        runTest {
            signedIn().send("account")
            assertTrue("r1" in storage.read("session")!!)
        }

    @Test
    fun two_requests_renew_the_session_once() =
        runTest {
            val session = signedIn()
            List(2) { async { session.send("account") } }.awaitAll()
            assertEquals(1, accounts.find("connect/token").size)
        }

    @Test
    fun an_expired_short_token_is_renewed_and_the_request_repeated() =
        runTest {
            val session = signedIn()
            session.send("account")
            accounts.refuse("account", "request.sign_in_required", status = HttpStatusCode.Unauthorized)
            session.send("account")
            assertEquals(3, accounts.find("account").size)
            assertEquals(2, accounts.find("connect/token").size)
        }

    @Test
    fun another_refusal_is_not_repeated() =
        runTest {
            val session = signedIn()
            accounts.refuse("account", "request.not_allowed", status = HttpStatusCode.Forbidden)
            assertFailsWith<ServerRefusal> { session.send("account") }
            assertEquals(1, accounts.find("account").size)
        }

    @Test
    fun a_server_problem_while_renewing_keeps_the_session() =
        runTest {
            val session = signedIn()
            accounts.refuse("connect/token", "request.service_off", status = HttpStatusCode.ServiceUnavailable)
            assertFailsWith<ServerRefusal> { session.send("account") }
            assertTrue(session.state.value.isSignedIn)
            session.send("account")
        }

    @Test
    fun a_refused_long_token_ends_the_session() =
        runTest {
            val session = signedIn()
            accounts.refuse("connect/token", "sessions.ended", status = HttpStatusCode.Unauthorized)
            assertTrue(assertFailsWith<ServerRefusal> { session.send("account") }.isSignedOut)
            assertFalse(session.state.value.isSignedIn)
            assertTrue(session.state.value.wasEnded)
            assertFailsWith<ServerRefusal> { session.send("account") }
        }

    @Test
    fun the_account_is_known_after_a_restart() =
        runTest {
            signedIn().readAccount()
            val later = Session(storage, fakeServer(answer = accounts.answer))
            assertEquals(
                "Salma",
                later.state.value.account
                    ?.name,
            )
        }
}
