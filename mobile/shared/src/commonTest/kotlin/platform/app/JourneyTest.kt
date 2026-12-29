package platform.app

import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.flow
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.currentTime
import kotlinx.coroutines.test.runTest
import kotlinx.io.IOException
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.jsonObject
import platform.app.files.tolerantJson
import platform.app.holemap.Place
import platform.app.riding.Fix
import platform.app.riding.LocationSource
import platform.app.riding.RideReport
import platform.app.riding.RideRun
import platform.app.settings.Preferences
import platform.app.signals.Voice
import platform.app.storage.MemoryStorage
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

@OptIn(ExperimentalCoroutinesApi::class)
class JourneyTest : ScreenTest() {
    private val start = Place(23.78, 90.4)
    private val hole = Place(23.78, 90.405)
    private val storage = MemoryStorage()
    private var mapStorage = MemoryStorage()
    private var metres = 0.0

    private inner class Ear : Voice {
        val heard = mutableListOf<Pair<String, Double>>()
        override val canSpeak = true
        override val isReady = true

        override fun prepare(language: String) = Unit

        override suspend fun say(
            text: String,
            within: Duration,
        ): Boolean {
            heard += text to start.metresTo(hole) - metres
            return true
        }

        override fun beep() = true

        override fun release() = Unit
    }

    private fun TestScope.ride(
        isOnline: Boolean,
        muted: Set<String> = emptySet(),
        types: String = phoneSamples.getValue("danger-types"),
    ): List<Pair<String, Double>> {
        val ear = Ear()
        metres = 0.0
        val road =
            LocationSource { every ->
                flow {
                    delay(5.seconds)
                    while (metres < 700) {
                        emit(Fix(start.moved(90.0, metres), 4.0, currentTime.milliseconds, 11.0, direction = 90.0))
                        delay(every)
                        metres += 11
                    }
                }
            }
        val device =
            fakeDevice(
                storage,
                mapStorage = mapStorage,
                voice = ear,
                locations = road,
                elapsed = { currentTime.milliseconds },
            ) {
                if (!isOnline) throw IOException("off")
                when (it.url.encodedPath.substringAfterLast('/')) {
                    "hole-map" -> json(phoneSamples.getValue("hole-map"))
                    "cells" -> json(phoneSamples.getValue("cells"))
                    "danger-types" -> json(types)
                    else -> json("{}")
                }
            }
        device.preferences.change(Preferences(muted = muted))
        val run = RideRun(backgroundScope) { device.open().also { it.rides.stop() } }
        run.start()
        advanceTimeBy(90.seconds)
        run.stop()
        return ear.heard
    }

    @Test
    fun a_hole_from_the_server_is_spoken_in_time_online_and_later_offline() =
        runTest {
            val online = ride(isOnline = true)
            assertEquals("Pothole ahead, slow down", online.first().first)
            assertTrue(online.first().second >= 100, "$online")

            assertEquals(online.first().first, ride(isOnline = false).first().first)
        }

    @Test
    fun a_serious_danger_can_not_be_muted_and_the_team_can_switch_it_off() =
        runTest {
            assertEquals("Pothole ahead, slow down", ride(isOnline = true, muted = setOf("pothole")).first().first)
            mapStorage = MemoryStorage()
            val off = phoneSamples.getValue("danger-types").replace("\"on\": true", "\"on\": false")
            assertTrue(ride(isOnline = true, types = off).none { "Pothole" in it.first })
        }

    @Test
    fun the_counts_have_the_form_the_server_is_tested_with() {
        val sample = phoneSamples.getValue("ride-report")
        val sent = tolerantJson.encodeToString(tolerantJson.decodeFromString<RideReport>(sample))
        assertEquals(
            tolerantJson.decodeFromString<JsonElement>(sample).jsonObject,
            tolerantJson.decodeFromString<JsonElement>(sent).jsonObject,
        )
    }
}
