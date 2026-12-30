package platform.app

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.runTest
import kotlinx.io.files.Path
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.account.Session
import platform.app.connection.ServerRefusal
import platform.app.joining.PaperBox
import platform.app.joining.PaperDraft
import platform.app.joining.PaperKind
import platform.app.joining.TakenPicture
import platform.app.reporting.ShotFolder
import platform.app.reporting.ShotKind
import platform.app.storage.MemoryStorage
import platform.app.storage.Storage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertTrue
import kotlin.uuid.Uuid

@OptIn(ExperimentalCoroutinesApi::class)
class PaperBoxTest {
    private val server = FakeIdentity()
    private val safe = MemoryStorage()
    private val folder = ShotFolder(Path(SystemTemporaryDirectory, "box-${Uuid.random()}"))
    private val session = Session(safe, fakeServer(answer = server.answer))
    private val face = PaperKind("face", pictures = listOf("Front"))

    private fun createBox() = PaperBox(safe, session, folder, 5)

    private suspend fun signIn(account: String = "a1") {
        server.account = account
        session.signIn(emptyMap())
        session.readAccount()
    }

    private fun PaperBox.takeFace(): String {
        val name = folder.reserve(ShotKind.Picture)
        folder.write(name, "picture".encodeToByteArray())
        change(PaperDraft(face.key)) { it.copy(pictures = mapOf("Front" to TakenPicture(name))) }
        return name
    }

    @Test
    fun a_phone_without_papers_writes_nothing_down() =
        runTest {
            val writes = mutableListOf<String>()
            val watched =
                object : Storage by safe {
                    override fun write(
                        name: String,
                        value: String?,
                    ) {
                        writes += name
                    }
                }
            val box = PaperBox(watched, session, folder, 5)
            backgroundScope.launch(UnconfinedTestDispatcher(testScheduler)) { box.keepClean() }

            assertEquals(emptyList(), writes)
        }

    @Test
    fun a_draft_is_there_after_a_restart() =
        runTest {
            signIn()
            val name = createBox().takeFace()

            val next = createBox()
            assertEquals(
                name,
                next.drafts.value
                    .single()
                    .pictures
                    .getValue("Front")
                    .name,
            )
            assertTrue(folder.has(name))
        }

    @Test
    fun a_replaced_picture_leaves_the_phone() =
        runTest {
            signIn()
            val box = createBox()
            val first = box.takeFace()
            val second = box.takeFace()

            assertFalse(folder.has(first))
            assertTrue(folder.has(second))
        }

    @Test
    fun signing_out_or_another_account_leaves_no_paper_behind() =
        runTest(UnconfinedTestDispatcher()) {
            signIn()
            val box = createBox()
            backgroundScope.launch(Dispatchers.Unconfined) { box.keepClean() }
            val first = box.takeFace()
            assertTrue(folder.has(first))
            session.forget()
            assertFalse(folder.has(first))
            assertEquals(emptyList(), box.drafts.value)

            signIn()
            val second = box.takeFace()
            signIn("a2")
            assertFalse(folder.has(second))
        }

    @Test
    fun a_picture_that_is_gone_from_the_phone_is_asked_for_again() =
        runTest {
            signIn()
            val box = createBox()
            folder.delete(box.takeFace())

            val refusal = assertFailsWith<ServerRefusal> { box.send(face, null, "rider/papers") }
            assertTrue(refusal.has("papers.unknown_picture"))
            assertFalse(
                box.drafts.value
                    .single()
                    .isFull(face),
            )
            assertEquals(emptyList(), server.find("identity/rider/papers"))
        }
}
