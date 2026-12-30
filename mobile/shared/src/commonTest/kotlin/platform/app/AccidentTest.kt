package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextClearance
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.v2.runComposeUiTest
import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.datetime.DateTimeUnit
import kotlinx.datetime.LocalDate
import kotlinx.datetime.minus
import kotlinx.datetime.plus
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.files.SystemTemporaryDirectory
import kotlinx.serialization.builtins.ListSerializer
import platform.app.accident.AccidentBook
import platform.app.accident.AccidentPicture
import platform.app.accident.AccidentReport
import platform.app.accident.AccidentRules
import platform.app.accident.ShareSheet
import platform.app.accident.findAidReminder
import platform.app.accident.toDay
import platform.app.accident.write
import platform.app.account.OwnAge
import platform.app.account.Session
import platform.app.connection.Install
import platform.app.connection.PhoneSystem
import platform.app.connection.ServerRefusal
import platform.app.emergency.OfficeNumber
import platform.app.emergency.Spot
import platform.app.emergency.officesFor
import platform.app.files.BuiltInFiles
import platform.app.holemap.Place
import platform.app.reporting.FileSender
import platform.app.reporting.ShotFolder
import platform.app.reporting.ShotKind
import platform.app.reporting.ShotResult
import platform.app.storage.MemoryStorage
import platform.app.storage.Saved
import platform.app.texts.Texts
import platform.app.texts.day
import platform.app.texts.readTexts
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertFalse
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.time.Duration.Companion.days
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Instant
import kotlin.uuid.Uuid

private const val PART = 5

private class FakeShare(
    private val opens: Boolean = true,
) : ShareSheet {
    val sent = mutableListOf<Pair<String, List<Path>>>()

    override suspend fun open(
        title: String,
        text: String,
        files: List<Path>,
        type: String,
    ): Boolean {
        sent += text to files
        return opens
    }
}

@OptIn(ExperimentalTestApi::class, ExperimentalCoroutinesApi::class)
class AccidentTest : ScreenTest() {
    private val place = Path(SystemTemporaryDirectory, "accidents-${Uuid.random()}")
    private val folder = ShotFolder(place)
    private val safe = MemoryStorage()
    private val evidence = FakeEvidence().apply { stateAfter = "Checked" }
    private val day = Instant.parse("2027-01-01T04:00:00Z")
    private var now = day

    private val report = AccidentReport("r1", day, LocalDate(2027, 1, 1), "10:00", "Invented Road")

    @AfterTest
    fun clean() {
        if (!SystemFileSystem.exists(place)) return
        SystemFileSystem.list(place).forEach { SystemFileSystem.delete(it) }
        SystemFileSystem.delete(place)
    }

    private val session = Session(safe, fakeServer(answer = evidence.answer))

    private fun ageOf(session: Session): OwnAge {
        val server = fakeServer(answer = evidence.answer)
        return OwnAge(session, server, Install(safe, { ByteArray(it) }, server, sampleApp, PhoneSystem.Android))
    }

    private fun book(): AccidentBook {
        val age = ageOf(session)
        return AccidentBook(
            safe,
            session,
            FileSender(session, folder, age, 60),
            folder,
            AccidentRules(1, { PART }, { 365 }),
        ) { now }
    }

    private suspend fun signIn() {
        session.signIn(emptyMap())
        session.readAccount()
    }

    private fun picture(content: String = "a picture"): AccidentPicture {
        val name = folder.reserve(ShotKind.Picture)
        folder.write(name, content.encodeToByteArray())
        return AccidentPicture(name)
    }

    private suspend fun AccidentBook.read() = reports.first()

    private suspend fun hide(vararg pictures: AccidentPicture): Pair<AccidentBook, AccidentReport> {
        signIn()
        val book = book()
        book.keep(report.copy(pictures = pictures.toList()))
        book.hideFaces("r1")
        return book to book.read().single()
    }

    @Test
    fun a_picture_comes_back_with_hidden_faces_and_leaves_the_server() =
        runTest {
            val first = picture()
            val (book, found) = hide(first, picture("another"))

            assertTrue(found.isSettled)
            assertEquals(2, found.pictures.mapNotNull { it.hidden }.size)
            assertEquals(FakeEvidence.HIDDEN, book.readPicture(found.pictures[0].hidden!!).decodeToString())
            assertTrue(found.pictures[0].hidden!!.endsWith(".webp"))
            assertEquals(found.pictures.map { it.name.substringBefore('.') }, evidence.deleted)
            assertEquals("a1", found.owner)
            assertTrue(evidence.reports.isEmpty())
        }

    @Test
    fun a_picture_is_awaited_until_it_is_checked() =
        runTest {
            evidence.stateAfter = "Received"
            signIn()
            val book = book()
            val picture = picture()
            book.keep(report.copy(pictures = listOf(picture)))
            val work = launch { book.hideFaces("r1") }
            advanceTimeBy(5.minutes)
            assertFalse(book.read().single().isSettled)
            evidence.setState(picture.name.substringBefore('.'), "Checked")
            advanceTimeBy(30.minutes)
            assertTrue(work.isCompleted)
            assertTrue(book.read().single().isSettled)
        }

    @Test
    fun a_refused_picture_is_left_out_with_its_reason() =
        runTest {
            evidence.stateAfter = "Locked"
            evidence.refusal = "uploads.not_allowed"
            val (_, found) = hide(picture())
            assertEquals(
                "uploads.not_allowed",
                found.pictures
                    .single()
                    .problem
                    ?.code,
            )
            assertNull(found.pictures.single().hidden)
            assertTrue(evidence.deleted.isEmpty())
        }

    @Test
    fun a_lost_or_empty_picture_never_blocks_the_report() =
        runTest {
            val (_, found) = hide(AccidentPicture("gone.jpg"))
            assertEquals(
                "app.accident_picture_not_usable",
                found.pictures
                    .single()
                    .problem
                    ?.code,
            )
        }

    @Test
    fun a_picture_the_server_forgot_is_left_out() =
        runTest {
            evidence.refuse("evidence/uploads", "uploads.sent_before", HttpStatusCode.Conflict)
            val (_, found) = hide(picture())
            assertEquals(
                "app.accident_picture_not_usable",
                found.pictures
                    .single()
                    .problem
                    ?.code,
            )
        }

    @Test
    fun without_internet_the_pictures_wait_and_can_be_tried_again() =
        runTest {
            signIn()
            val book = book()
            book.keep(report.copy(pictures = listOf(picture())))
            evidence.isOnline = false
            val refusal = assertFailsWith<ServerRefusal> { book.hideFaces("r1") }
            assertEquals("app.accident_later", refusal.problems.single().code)
            assertFalse(book.read().single().isSettled)

            evidence.isOnline = true
            book.hideFaces("r1")
            assertTrue(book.read().single().isSettled)
        }

    @Test
    fun a_missing_age_is_explained() =
        runTest {
            evidence.age = """{ "stated": false, "needsGuardian": false }"""
            val refusal = assertFailsWith<ServerRefusal> { hide(picture()) }
            assertEquals("uploads.age_needed", refusal.problems.single().code)
        }

    @Test
    fun a_copy_that_cannot_be_deleted_changes_nothing_for_the_rider() =
        runTest {
            evidence.refuse("evidence/uploads/delete", "request.unexpected", HttpStatusCode.InternalServerError)
            val (_, found) = hide(picture())
            assertTrue(found.isSettled)
        }

    @Test
    fun a_report_survives_a_restart_and_belongs_to_its_owner() =
        runTest {
            signIn()
            book().keep(report)
            assertEquals(listOf("r1"), book().read().map { it.id })

            val other = Session(MemoryStorage(), fakeServer(answer = evidence.answer))
            val age = ageOf(other)
            val sender = FileSender(other, folder, age, 60)
            val signedOut = AccidentBook(safe, other, sender, folder, AccidentRules(1, { PART }, { 365 })) { now }
            assertTrue(signedOut.read().isEmpty())
        }

    @Test
    fun another_account_and_old_age_remove_reports_and_pictures() =
        runTest {
            val old = picture()
            val foreign = picture()
            val fresh = picture()
            val all =
                listOf(
                    report.copy(id = "old", madeAt = day - 366.days, pictures = listOf(old)),
                    report.copy(id = "foreign", owner = "a2", pictures = listOf(foreign)),
                    report.copy(id = "fresh", pictures = listOf(fresh)),
                )
            Saved(safe, "accident-reports", LISTED).write(all)
            val book = book()
            val job = launch { book.keepClean() }
            runCurrent()
            assertTrue(folder.has(foreign.name))
            assertFalse(folder.has(old.name))
            signIn()
            runCurrent()
            assertEquals(listOf("fresh"), book.read().map { it.id })
            assertFalse(folder.has(foreign.name))
            assertTrue(folder.has(fresh.name))
            job.cancel()
        }

    @Test
    fun forgotten_pictures_are_removed_with_the_next_report() =
        runTest {
            val lost = picture()
            val used = picture()
            val book = book()
            book.keep(report.copy(pictures = listOf(used)))
            assertFalse(folder.has(lost.name))
            assertTrue(folder.has(used.name))
            book.delete(book.read().single())
            assertFalse(folder.has(used.name))
            assertTrue(book.read().isEmpty())
        }

    @Test
    fun the_text_holds_only_what_was_written() {
        val texts = Texts(WORDS, WORDS)
        assertEquals("T\ntime 1 January 2027 at 10:00\nplace Invented Road\nend", texts.write(report, null))
        assertEquals(
            "T\ntime 1 January 2027\nroad Pothole\nwords I fell.\nquestion 1001\nend",
            texts.write(report.copy(time = " ", place = " ", words = " I fell. ", question = 1001), "Pothole"),
        )
    }

    private fun office(
        id: String,
        vararg roads: String,
        kind: String = "RoadOffice",
    ) = OfficeNumber(id, kind, "Office $id", "01000000001", checkedAt = day, roads = roads.toList())

    @Test
    fun a_day_is_written_in_full() =
        runTest { assertEquals("1 January 2027", BuiltInFiles.readTexts().day(LocalDate(2027, 1, 1))) }

    @Test
    fun the_office_of_the_road_comes_before_the_general_one() {
        val all = listOf(office("all"), office("own", "Invented Road"), office("police", kind = "Police"))
        assertEquals(listOf("own"), all.officesFor("invented road").map { it.id })
        assertEquals(listOf("all"), all.officesFor("Drawn Street").map { it.id })
        assertEquals(listOf("all"), all.officesFor(null).map { it.id })
        assertTrue(listOf(office("own", "Invented Road")).officesFor("Drawn Street").isEmpty())
    }

    @Test
    fun the_aid_reminder_comes_near_the_last_day_and_ends_after_it() {
        val settings = builtInSettings(mapOf("aid.days" to "30", "aid.remind_days" to "10"))
        val later = report.copy(id = "r2", day = LocalDate(2027, 1, 5))
        val all = listOf(later, report)

        fun remind(
            date: LocalDate,
            reports: List<AccidentReport> = all,
        ) = reports.findAidReminder(settings, date)?.id

        assertNull(remind(LocalDate(2027, 1, 20)))
        assertEquals("r1", remind(LocalDate(2027, 1, 21)))
        assertEquals("r1", remind(LocalDate(2027, 1, 31)))
        assertEquals("r2", remind(LocalDate(2027, 2, 1)))
        assertNull(remind(LocalDate(2027, 2, 5)))
        assertNull(remind(LocalDate(2027, 1, 31), listOf(report.copy(remindsOfAid = false))))
    }

    @Test
    fun an_aid_reminder_is_shown_and_can_be_closed() =
        runComposeUiTest {
            val today = Clock.System.now().toDay()
            val old = report.copy(madeAt = Clock.System.now(), day = today.minus(25, DateTimeUnit.DAY))
            Saved(safe, "accident-reports", LISTED).write(listOf(old))
            start(FakeShare())
            onNodeWithText("You can ask for government aid until", substring = true).assertExists()
            onNodeWithText("Don't remind me again").performClick()
            waitForIdle()
            onNodeWithText("You can ask for government aid until", substring = true).assertDoesNotExist()
            assertEquals(false, Saved(safe, "accident-reports", LISTED).read()?.single()?.remindsOfAid)
        }

    @Test
    fun the_check_page_names_the_office_and_the_last_day() =
        runComposeUiTest {
            val texts = runBlocking { BuiltInFiles.readTexts() }
            val today = Clock.System.now().toDay()
            val storage = MemoryStorage()
            Saved(storage, "emergency-numbers", ListSerializer(OfficeNumber.serializer()))
                .write(listOf(office("own", "Invented Road")))
            val fresh = report.copy(madeAt = Clock.System.now(), day = today, road = "Invented Road")
            val passed = fresh.copy(id = "r2", day = today.minus(31, DateTimeUnit.DAY), road = null, time = "")
            Saved(safe, "accident-reports", LISTED).write(listOf(fresh, passed))
            start(FakeShare(), storage = storage)
            tap(texts.day(today) + ", 10:00")
            onNodeWithText("Office own").assertExists()
            onNodeWithText("Apply by ${texts.day(today.plus(30, DateTimeUnit.DAY))}", substring = true).assertExists()
            onNodeWithText("Open Form 32").assertExists()
            onNodeWithContentDescription("Back").performScrollTo().performClick()
            waitForIdle()
            tap(texts.day(passed.day))
            onNodeWithText("No checked road office is known for this place.").assertExists()
            onNodeWithText("has passed", substring = true).assertExists()
        }

    private fun ComposeUiTest.tap(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.fill(
        label: String,
        text: String,
    ) {
        val entry = onNode(hasText(label) and hasSetTextAction())
        entry.performScrollTo().performTextClearance()
        entry.performTextInput(text)
    }

    private fun ComposeUiTest.start(
        share: ShareSheet,
        camera: FakeCamera = FakeCamera(),
        storage: MemoryStorage = MemoryStorage(),
    ) {
        setContent {
            App(
                fakeDevice(
                    storage = storage,
                    safeStorage = safe,
                    accidents = folder,
                    share = share,
                    camera = camera,
                    answer = evidence.answer,
                ),
            )
        }
        waitForIdle()
        onNode(hasText("Help") and hasClickAction()).performClick()
        tap("Accident report")
    }

    @Test
    fun a_report_without_an_account_and_a_place_is_seen_first_and_then_sent() =
        runComposeUiTest {
            val share = FakeShare()
            start(share)
            onNodeWithText("You haven't made a report yet.").assertExists()
            tap("Make a report")
            onNodeWithText("Use the last place this phone knows").assertDoesNotExist()
            onNodeWithText("A question to the team", substring = true).assertDoesNotExist()
            onNodeWithContentDescription("One day later").assertIsNotEnabled()
            repeat(2) { onNodeWithContentDescription("One day earlier").performClick() }
            onNodeWithContentDescription("One day later").performClick()
            fill("At what time?", "about nine")
            fill("What happened?", "I fell.")
            tap("Pothole")
            tap("Check the report")
            assertTrue(share.sent.isEmpty())
            val today = Clock.System.now().toDay()
            val texts = runBlocking { BuiltInFiles.readTexts() }
            val yesterday = texts.day(today.minus(1, DateTimeUnit.DAY)) + ", about nine"
            val text =
                "Accident report\nWhen: $yesterday\nProblem on the road: Pothole\n" +
                    "What happened: I fell.\nWritten by the rider in the Dishari app."
            onNodeWithText(text).assertExists()
            tap("Send, and choose who gets it")
            assertEquals(listOf(text to emptyList()), share.sent)
            onNodeWithContentDescription("Back").performScrollTo().performClick()
            tap(yesterday)
            tap("Delete this report")
            onNodeWithText("You haven't made a report yet.").assertExists()
        }

    @Test
    fun the_last_known_place_can_be_used() =
        runComposeUiTest {
            val storage = MemoryStorage()
            Saved(storage, "last-spot", Spot.serializer()).write(Spot(Place(23.75, 90.39), 5.0, Clock.System.now()))
            start(FakeShare(), storage = storage)
            tap("Make a report")
            tap("Use the last place this phone knows")
            onNodeWithText("23.75, 90.39", substring = true).assertExists()
            onNodeWithText("Use the last place this phone knows").assertDoesNotExist()
        }

    @Test
    fun pictures_need_an_account_but_the_text_does_not() =
        runComposeUiTest {
            val share = FakeShare(opens = false)
            start(share)
            tap("Make a report")
            tap("Add a picture")
            tap("Check the report")
            onNodeWithText("Hide faces and number plates").assertDoesNotExist()
            tap("Send without these pictures")
            assertEquals(emptyList(), share.sent.single().second)
            onNodeWithText("This phone couldn't open the list of apps for sending.").assertExists()
            tap("Open my account")
        }

    @Test
    fun hidden_pictures_are_sent_and_the_first_ones_never() =
        runComposeUiTest {
            runBlocking { signIn() }
            val share = FakeShare()
            start(share)
            tap("Make a report")
            tap("Add a picture")
            tap("Add a picture")
            tap("Remove file 1")
            tap("Check the report")
            tap("Hide faces and number plates")
            waitUntil(timeoutMillis = 5000) { evidence.deleted.size == 1 }
            onNodeWithText("Picture 1").assertExists()
            tap("Send, and choose who gets it")
            val sent =
                share.sent
                    .single()
                    .second
                    .single()
            assertTrue(sent.name.endsWith("-hidden.webp"))
        }

    @Test
    fun going_back_keeps_nothing() =
        runComposeUiTest {
            start(FakeShare(), FakeCamera(ShotResult.Taken))
            tap("Make a report")
            tap("Add a picture")
            onNodeWithContentDescription("Back").performScrollTo().performClick()
            waitForIdle()
            onNodeWithText("You haven't made a report yet.").assertExists()
            assertTrue(SystemFileSystem.list(place).isEmpty())
        }

    private companion object {
        val LISTED = ListSerializer(AccidentReport.serializer())
        val WORDS =
            mapOf(
                "app.accident" to "T",
                "app.accident_made_with" to "end",
                "app.accident_when" to "{day} at {time}",
                "app.whole_day" to "{day} {month} {year}",
                "month.1" to "January",
                "app.accident_line.time" to "time {value}",
                "app.accident_line.place" to "place {value}",
                "app.accident_line.road" to "road {value}",
                "app.accident_line.words" to "words {value}",
                "app.accident_line.question" to "question {value}",
            )
    }
}
