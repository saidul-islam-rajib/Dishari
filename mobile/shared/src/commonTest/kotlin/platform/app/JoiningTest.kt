package platform.app

import androidx.compose.ui.test.ComposeUiTest
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.v2.runComposeUiTest
import kotlinx.coroutines.runBlocking
import kotlinx.datetime.DateTimeUnit
import kotlinx.datetime.plus
import kotlinx.io.files.Path
import kotlinx.io.files.SystemTemporaryDirectory
import platform.app.accident.toDay
import platform.app.account.Session
import platform.app.reporting.ShotFolder
import platform.app.reporting.ShotKind
import platform.app.reporting.ShotResult
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.time.Clock
import kotlin.uuid.Uuid

@OptIn(ExperimentalTestApi::class)
class JoiningTest : ScreenTest() {
    private val server = FakeIdentity()
    private val safe = MemoryStorage()
    private val storage = MemoryStorage()
    private val folder = ShotFolder(Path(SystemTemporaryDirectory, "papers-${Uuid.random()}"))
    private var camera = FakeCamera()
    private val today = Clock.System.now().toDay()

    private fun ComposeUiTest.open(
        part: String = "Rider account",
        isOnline: Boolean = true,
    ) {
        val session = Session(safe, fakeServer(answer = server.answer))
        runBlocking {
            session.signIn(emptyMap())
            session.readAccount()
        }
        server.isOnline = isOnline
        setContent { App(fakeDevice(storage, safe, camera = camera, papers = folder, answer = server.answer)) }
        waitForIdle()
        onNode(hasText("Account") and hasClickAction()).performClick()
        waitForIdle()
        press(part)
    }

    private fun ComposeUiTest.press(text: String) {
        onNode(hasText(text) and hasClickAction()).performScrollTo().performClick()
        waitForIdle()
    }

    private fun ComposeUiTest.type(
        label: String,
        text: String,
    ) {
        onNode(hasText(label) and hasSetTextAction()).performScrollTo().performTextReplacement(text)
        waitForIdle()
    }

    private fun ComposeUiTest.see(text: String) = onNodeWithText(text).assertExists()

    private fun ComposeUiTest.goBack() {
        onNodeWithContentDescription("Back").performScrollTo().performClick()
        waitForIdle()
    }

    private fun readValue(
        body: String,
        name: String,
    ) = Regex(""""$name":"([^"]+)"""").find(body)!!.groupValues[1]

    @Test
    fun a_rider_account_is_opened_with_the_city_and_the_name() =
        runComposeUiTest {
            open()
            press("Sylhet")
            type("Full name", " Jamal Uddin ")
            type("Friend's code (optional)", "SALMA10")
            press("Continue")

            assertEquals(
                """{"city":"Sylhet","name":"Jamal Uddin","invitedBy":"SALMA10"}""",
                server.find("identity/rider").single(),
            )
            see("1 of 3 steps done")
            see("The list of papers comes when you have chosen your vehicle.")
            onNodeWithText("Send to the team").performScrollTo().assertIsNotEnabled()
        }

    @Test
    fun without_internet_the_first_look_can_be_tried_again() =
        runComposeUiTest {
            open(isOnline = false)
            see("There is no internet right now. Try again when you are connected.")
            server.isOnline = true
            press("Try again")
            see("Open a rider account")
        }

    @Test
    fun a_vehicle_is_saved_and_brings_its_papers() =
        runComposeUiTest {
            server.rider = riderWith()
            open()
            press("Your vehicle")
            press("Car")
            type("Number plate", "Dhaka Metro GA 11-2222")
            type("Brand", "Toyota")
            type("Model", "Axio")
            type("Colour", "White")
            onNodeWithText("Save").performScrollTo().assertIsNotEnabled()
            type("Year it was made", "20x15")
            press("This vehicle is mine")
            see("A letter of the owner is needed then.")
            server.rider = riderWith(vehicles = listOf(BIKE), steps = listOf(step("face", "Missing")))
            press("Save")

            val body = server.find("identity/rider/vehicles").single()
            assertTrue(""""kind":"Car","brand":"Toyota","model":"Axio","color":"White","year":2015""" in body, body)
            assertTrue(""""isOwn":false""" in body)
            see("LA 21-4587, Yamaha FZS")
            see("Photo of your face")
            see("2 of 4 steps done")
        }

    @Test
    fun another_vehicle_is_used_and_removed() =
        runComposeUiTest {
            server.rider = riderWith(vehicles = listOf(BIKE, OTHER_BIKE))
            open()
            press("Your vehicle")
            see("Scooter, Vespa S, Red")
            see("You ride with this one")
            onNodeWithText("Ride with LA 21-4587").assertDoesNotExist()

            press("Ride with LA 33-1111")
            assertEquals("""{"id":"v2"}""", server.find("identity/rider/vehicles/use").single())
            server.refuse("identity/rider/vehicles/remove", "riders.vehicle_in_use")
            press("Remove LA 33-1111")
            see("You are using this vehicle. Choose another one first.")

            server.rider = riderWith(vehicles = listOf(BIKE))
            press("Remove LA 33-1111")
            onNodeWithText("Remove LA 33-1111").assertDoesNotExist()

            press("Change LA 21-4587")
            type("Colour", "Blue")
            press("Save")
            assertTrue(""""id":"v1"""" in server.find("identity/rider/vehicles").single())
            press("Add a vehicle")
            onNodeWithText("Save").performScrollTo().assertIsNotEnabled()
            goBack()
            see("Your vehicles")
        }

    @Test
    fun a_paper_with_two_sides_and_a_number_is_sent() =
        runComposeUiTest {
            server.rider = riderWith(vehicles = listOf(BIKE), steps = listOf(step("national_id", "Missing")))
            open()
            press("National ID")
            press("Take the picture: Front")
            type("Number on the paper", "1234567890")
            onNodeWithText("Save this paper").performScrollTo().assertIsNotEnabled()
            press("Take the picture: Back")
            server.afterSend = {
                server.rider = riderWith(vehicles = listOf(BIKE), steps = listOf(step("national_id", "Given")))
            }
            press("Save this paper")

            assertEquals(listOf("picture", "picture"), server.find("identity/pictures"))
            val body = server.find("identity/rider/papers").single()
            assertTrue(""""kind":"national_id"""" in body && """"number":"1234567890"""" in body, body)
            assertTrue(""""side":"Front"""" in body && """"side":"Back"""" in body, body)
            see("Ready to send")
            assertEquals(ShotKind.Picture, camera.asked.first().first)
            assertEquals(listOf(2000, 2000), camera.shrunk)
        }

    @Test
    fun a_paper_begun_before_the_app_closed_goes_on_and_sends_no_picture_twice() =
        runComposeUiTest {
            server.rider = riderWith(vehicles = listOf(BIKE), steps = listOf(step("tax_token", "Missing")))
            open()
            press("Tax token")
            press("Take the picture")
            type("Day", "31")
            type("Month", "2")
            type("Year", "2028")
            press("Save this paper")
            see("This day doesn't exist. Check the day, month and year.")
            assertEquals(0, server.find("identity/pictures").size)

            type("Day", "29")
            server.refuse("identity/rider/papers", "papers.ended")
            press("Save this paper")
            see("This paper has already ended. Send a valid one.")

            goBack()
            press("Tax token")
            see("Take it again")
            press("Save this paper")
            assertEquals(1, server.find("identity/pictures").size)
            val tries = server.find("identity/rider/papers")
            assertTrue(""""vehicleId":"v1"""" in tries.last() && """"lastDay":"2028-02-29"""" in tries.last())
            assertEquals(readValue(tries[0], "id"), readValue(tries[1], "id"))
        }

    @Test
    fun a_changed_paper_is_a_new_one_and_a_lost_picture_is_sent_again() =
        runComposeUiTest {
            server.rider = riderWith(vehicles = listOf(BIKE), steps = listOf(step("tax_token", "Missing")))
            open()
            press("Tax token")
            press("Take the picture")
            type("Day", "1")
            type("Month", "3")
            type("Year", "2028")
            server.refuse("identity/rider/papers", "papers.unknown_picture")
            press("Save this paper")
            see("This picture is not known. Take it again.")
            type("Day", "2")
            press("Save this paper")

            assertEquals(2, server.find("identity/pictures").size)
            val tries = server.find("identity/rider/papers")
            assertTrue(readValue(tries[0], "id") != readValue(tries[1], "id"))
        }

    @Test
    fun without_internet_the_paper_stays_on_the_phone() =
        runComposeUiTest {
            server.rider = riderWith(vehicles = listOf(BIKE), steps = listOf(step("face", "Missing")))
            open()
            press("Photo of your face")
            press("Take the picture")
            server.isOnline = false
            press("Save this paper")
            see("Take it again")
            server.isOnline = true
            press("Save this paper")
            assertEquals(1, server.find("identity/rider/papers").size)
        }

    @Test
    fun a_refused_camera_says_how_to_go_on() =
        runComposeUiTest {
            camera = FakeCamera(ShotResult.NotAllowed)
            server.rider = riderWith(vehicles = listOf(BIKE), steps = listOf(step("face", "Missing")))
            open()
            press("Photo of your face")
            press("Take the picture")
            see("The phone doesn't let the app use the camera. Allow it to take pictures of your papers.")
            onNodeWithText("Save this paper").performScrollTo().assertIsNotEnabled()
        }

    @Test
    fun a_refused_paper_shows_why_and_can_be_sent_again() =
        runComposeUiTest {
            server.rider =
                riderWith(
                    state = "Refused",
                    vehicles = listOf(BIKE),
                    steps = listOf(step("face", "Refused"), step("national_id", "Accepted")),
                    papers =
                        """{ "id": "p1", "kind": "face", "state": "Refused",
                            "refusal": { "reason": "unclear", "note": "Take off the cap." } }""",
                    extra = """, "reason": "One paper is wrong"""",
                )
            open()
            see("The team can't approve this yet: One paper is wrong")
            see("Hard to read. Take off the cap.")
            press("Photo of your face")
            see("Send a new one. Hard to read. Take off the cap.")
            see("Take the picture")
        }

    @Test
    fun everything_done_is_sent_to_the_team() =
        runComposeUiTest {
            server.rider =
                riderWith(
                    vehicles = listOf(BIKE),
                    steps =
                        listOf(
                            step("face", "Given"),
                            step(
                                "tax_token",
                                "Missing",
                                """, "neededFrom": "${today.plus(9, DateTimeUnit.DAY)}"""",
                            ),
                        ),
                    hasPassedLesson = true,
                )
            open()
            see("5 of 5 steps done")
            onNodeWithText("Send to the team").performScrollTo().assertIsEnabled()
            server.rider =
                riderWith("Waiting", listOf(BIKE), listOf(step("face", "Waiting")), hasPassedLesson = true)
            press("Send to the team")

            assertEquals(1, server.find("identity/rider/send").size)
            see("We're checking your papers")
            onNodeWithText("Send to the team").assertDoesNotExist()
            press("Photo of your face")
            see("The team is checking this paper.")
            onNodeWithText("Save this paper").assertDoesNotExist()
        }

    @Test
    fun an_approved_rider_is_reminded_before_a_paper_ends() =
        runComposeUiTest {
            val soon = today.plus(20, DateTimeUnit.DAY)
            server.rider =
                riderWith(
                    "Approved",
                    listOf(BIKE),
                    listOf(
                        step("face", "Accepted"),
                        step("tax_token", "Accepted", """, "lastDay": "$soon""""),
                        step(
                            "national_id",
                            "Accepted",
                            """, "lastDay": "$soon", "hasNewer": true""",
                        ),
                    ),
                    hasPassedLesson = true,
                    extra = """, "goodUntil": "$soon"""",
                )
            open()
            see("You're a rider now")
            onNodeWithText("Tax token: ends on", substring = true).assertExists()
            onNodeWithText("National ID: ends on", substring = true).assertDoesNotExist()
            see("The team is checking the new one")
            press("Tax token")
            see("The team accepted this paper. You can send a newer one here.")
            see("Save this paper")
        }

    @Test
    fun a_stopped_rider_and_an_ended_paper_are_explained() =
        runComposeUiTest {
            server.rider =
                riderWith(
                    "Stopped",
                    listOf(BIKE),
                    listOf(step("tax_token", "Ended")),
                    hasPassedLesson = true,
                    extra = """, "reason": "A customer was hurt"""",
                )
            open()
            see("You get no trips now: A customer was hurt")
            see("This paper has ended. Send a new one.")
            onNodeWithText("Send to the team").assertDoesNotExist()
        }

    @Test
    fun an_approved_rider_with_an_ended_paper_is_told() =
        runComposeUiTest {
            server.rider =
                riderWith("Approved", listOf(BIKE), listOf(step("tax_token", "Ended")), hasPassedLesson = true)
            open()
            see("A paper is missing or has ended. You get no trips until the team has accepted it.")
            press("Tax token")
            see("This paper has ended. Send a new one.")
        }

    @Test
    fun the_lesson_is_read_answered_wrongly_and_passed() =
        runComposeUiTest {
            server.rider = riderWith()
            server.lessonResult =
                """{ "isPassed": false, "right": 1, "rightNeeded": 2,
                    "wrong": [{ "question": "first", "why": { "en": "Both heads need one." } }] }"""
            open()
            press("Safety lesson")
            see("Two helmets")
            press("Next")
            onNodeWithText("Next").performScrollTo().assertIsNotEnabled()
            press("Nobody")
            press("Next")
            goBack()
            press("Next")
            press("Stopped")
            press("Check my answers")

            assertEquals("""{"answers":{"first":0,"second":0}}""", server.find("identity/rider/lesson").single())
            see("1 of 2 answers are right, and 2 are needed. Read why, then answer again.")
            see("Both heads need one.")

            server.lessonResult = """{ "isPassed": true, "right": 2, "rightNeeded": 2, "wrong": [] }"""
            press("Answer again")
            press("Both")
            press("Next")
            press("Stopped")
            press("Check my answers")
            see("You passed. 2 of 2 answers are right.")
            press("Continue")
            see("Passed")
        }

    @Test
    fun a_lesson_without_internet_can_be_tried_again() =
        runComposeUiTest {
            server.rider = riderWith()
            open()
            server.isOnline = false
            press("Safety lesson")
            press("Try again")
            server.isOnline = true
            press("Try again")
            see("Two helmets")
        }

    @Test
    fun a_customer_proves_who_they_are() =
        runComposeUiTest {
            open("Prove who you are")
            onNodeWithText("Some offers are for one person only", substring = true).assertExists()
            press("Take the picture: Front")
            press("Take the picture: Back")
            type("Full name", "Jamal Uddin")
            type("Number on the paper", "1234567890")
            server.refuse("identity/person/national-id", "papers.used_elsewhere")
            press("Save this paper")
            see("This number is already used by another account. Contact support if it is yours.")

            server.person =
                """{ "name": "Jamal Uddin", "isChecked": false,
                    "nationalId": { "id": "n1", "kind": "national_id", "state": "Waiting" } }"""
            press("Save this paper")
            assertTrue(""""name":"Jamal Uddin"""" in server.find("identity/person/national-id").last())
            see("The team is checking this paper.")
        }

    @Test
    fun a_refused_or_checked_national_id_is_shown() =
        runComposeUiTest {
            server.person =
                """{ "name": "Jamal Uddin", "isChecked": false, "nationalId": { "id": "n1", "kind": "national_id",
                    "state": "Refused", "refusal": { "reason": "unclear" } } }"""
            open("Prove who you are")
            see("Send a new one. Hard to read.")
            server.person = """{ "name": "Jamal Uddin", "isChecked": true, "nationalId": null }"""
            goBack()
            press("Prove who you are")
            see("Your National ID is checked.")
            onNodeWithText("Save this paper").assertDoesNotExist()
        }
}
