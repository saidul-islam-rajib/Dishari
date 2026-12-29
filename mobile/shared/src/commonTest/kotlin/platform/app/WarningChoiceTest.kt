package platform.app

import platform.app.holemap.Danger
import platform.app.holemap.DangerType
import platform.app.holemap.Place
import platform.app.riding.Ahead
import platform.app.riding.ChoiceRules
import platform.app.riding.Position
import platform.app.riding.Warning
import platform.app.riding.WarningChoice
import platform.app.riding.WarningKind
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

val sampleChoiceRules =
    ChoiceRules(1, 5.0, 30.0, 2.5.seconds, 0.8.seconds, 3.seconds, 3.seconds, 25.0, true, 50.0, 4 / 3.6)

val sampleTypes =
    listOf("pothole" to false, "open_manhole" to false, "speed_breaker" to true, "loose_sand" to true)
        .associate { (key, canBeMuted) -> key to DangerType(key, true, canBeMuted, emptyMap()) }

class WarningChoiceTest : ScreenTest() {
    private val start = Place(23.8, 90.4)
    private var now = Duration.ZERO

    private class Heard(
        val warning: Warning,
        val at: Duration,
    ) {
        val short get() = "${warning.type} ${warning.kind}"
    }

    private fun danger(
        metres: Double,
        type: String = "pothole",
    ) = Danger("$type at $metres", type, start.moved(0.0, metres).latitude, start.moved(0.0, metres).longitude)

    private fun WarningChoice.at(
        metres: Double,
        kmh: Double,
        dangers: List<Danger>,
        wanted: Double = 150.0,
        muted: Set<String> = emptySet(),
        isSteady: Boolean = true,
        direction: Double? = 0.0,
        types: Map<String, DangerType> = sampleTypes,
    ): Warning? {
        val position = Position(start.moved(0.0, metres), kmh / 3.6, direction, 4.0, isSteady, now)
        val sign = if (direction == 180.0) -1 else 1
        val ahead =
            dangers
                .map { Ahead(it, (it.id.substringAfter(" at ").toDouble() - metres) * sign) }
                .filter { it.metres >= 0 }
                .sortedBy { it.metres }
        return choose(position, ahead, wanted, types, muted).also { now += 250.milliseconds }
    }

    private fun WarningChoice.ride(
        dangers: List<Danger>,
        kmh: Double = 50.0,
        from: Double = 0.0,
        to: Double = 500.0,
        wanted: Double = 150.0,
        muted: Set<String> = emptySet(),
    ): List<Heard> {
        val heard = mutableListOf<Heard>()
        val step = kmh / 3.6 / 4
        val direction = if (to > from) 0.0 else 180.0
        var at = from

        while (if (to > from) at <= to else at >= to) {
            val moment = now
            at(at, kmh, dangers, wanted, muted, direction = direction)?.let { heard += Heard(it, moment) }
            at += if (to > from) step else -step
        }
        return heard
    }

    private fun choice(rules: ChoiceRules = sampleChoiceRules) = WarningChoice(rules)

    private fun List<Heard>.short() = map { it.short }

    @Test
    fun one_hole_gives_exactly_one_warning_at_the_wanted_distance() {
        val heard = choice().ride(listOf(danger(400.0)))
        assertEquals(listOf("pothole Full"), heard.short())
        assertEquals(150.0, heard.single().warning.metres, 4.0)
    }

    @Test
    fun the_number_of_warnings_can_be_changed() {
        val heard = choice(sampleChoiceRules.copy(times = 2)).ride(listOf(danger(400.0)))
        assertEquals(listOf("pothole Full", "pothole Full"), heard.short())
        assertEquals(75.0, heard.last().warning.metres, 4.0)
    }

    @Test
    fun three_holes_within_five_metres_are_several() {
        val heard = choice().ride(listOf(400.0, 402.0, 405.0).map(::danger))
        assertTrue(heard.single().warning.isSeveral)
        assertEquals(
            3,
            heard
                .single()
                .warning.dangers.size,
        )
    }

    @Test
    fun a_long_row_of_close_holes_is_one_place() {
        assertEquals(1, choice().ride((0..10).map { danger(400.0 + it * 4) }).size)
    }

    @Test
    fun a_new_hole_beside_a_told_one_stays_quiet() {
        val choice = choice()
        val first = danger(400.0)
        assertEquals(1, choice.ride(listOf(first), to = 300.0).size)
        assertEquals(0, choice.ride(listOf(first, danger(403.0)), from = 300.0).size)
    }

    @Test
    fun holes_twenty_metres_apart_give_one_voice_and_then_beeps() {
        val heard = choice().ride(listOf(400.0, 420.0, 440.0).map(::danger))
        assertEquals(listOf("pothole Full", "pothole Repeat", "pothole Repeat"), heard.short())
        assertTrue(heard[1].at - heard[0].at >= 2.5.seconds)
        assertTrue(heard[2].at - heard[1].at >= 0.8.seconds)
    }

    @Test
    fun holes_far_apart_are_both_spoken() {
        val heard = choice().ride(listOf(300.0, 400.0).map(::danger))
        assertEquals(listOf("pothole Full", "pothole Full"), heard.short())
    }

    @Test
    fun the_more_serious_danger_comes_first() {
        val dangers = listOf(danger(400.0, "speed_breaker"), danger(420.0))
        assertEquals(listOf("pothole Full", "speed_breaker Repeat"), choice().ride(dangers).short())
        val turned = listOf(danger(400.0), danger(420.0, "speed_breaker"))
        assertEquals(listOf("pothole Full", "speed_breaker Repeat"), choice().ride(turned).short())
    }

    @Test
    fun a_different_serious_danger_is_spoken_even_when_it_follows_soon() {
        val dangers = listOf(danger(400.0, "speed_breaker"), danger(435.0, "open_manhole"))
        assertEquals(listOf("speed_breaker Full", "open_manhole Full"), choice().ride(dangers).short())
    }

    @Test
    fun a_hole_twenty_metres_ahead_never_speaks() {
        listOf(10.0, 25.0, 50.0, 90.0).forEach { kmh ->
            assertEquals(listOf("pothole Late"), choice().ride(listOf(danger(20.0)), kmh).short())
        }
        assertEquals(emptyList(), choice(sampleChoiceRules.copy(vibratesWhenLate = false)).ride(listOf(danger(20.0))))
    }

    @Test
    fun a_fast_rider_two_seconds_away_gets_no_speech() {
        assertEquals(listOf("pothole Late"), choice().ride(listOf(danger(55.0)), 90.0).short())
        assertEquals(listOf("pothole Full"), choice().ride(listOf(danger(55.0)), 40.0).short())
    }

    @Test
    fun a_late_danger_does_not_wait_for_the_voice() {
        val choice = choice()
        val far = danger(100.0)
        assertEquals(WarningKind.Full, choice.at(0.0, 40.0, listOf(far))?.kind)
        assertEquals(WarningKind.Late, choice.at(3.0, 40.0, listOf(danger(20.0), far))?.kind)
    }

    @Test
    fun ten_minutes_in_a_jam_give_no_repeat() {
        val choice = choice()
        val hole = listOf(danger(400.0))
        assertEquals(1, choice.ride(hole, to = 320.0).size)
        repeat(600 * 4) { assertEquals(null, choice.at(320.0 + it % 3, 0.0, hole)) }
        assertEquals(0, choice.ride(hole, 15.0, from = 320.0).size)
    }

    @Test
    fun standing_still_is_silent_and_starting_warns() {
        val choice = choice()
        val hole = listOf(danger(80.0))
        repeat(20) { assertEquals(null, choice.at(0.0, 2.0, hole)) }
        assertEquals(listOf("pothole Full"), choice.ride(hole, 15.0).short())
    }

    @Test
    fun coming_back_warns_again() {
        val choice = choice()
        val crossing = listOf(danger(400.0))
        assertEquals(1, choice.ride(crossing, to = 500.0).size)
        assertEquals(1, choice.ride(crossing, from = 560.0, to = 300.0).size)
    }

    @Test
    fun a_bend_that_hides_a_hole_for_a_moment_gives_no_second_warning() {
        val choice = choice()
        val hole = listOf(danger(400.0))
        assertEquals(1, choice.ride(hole, to = 280.0).size)
        assertEquals(0, choice.ride(emptyList(), from = 280.0, to = 330.0).size)
        assertEquals(0, choice.ride(hole, from = 330.0).size)
    }

    @Test
    fun only_types_that_may_be_muted_are_muted() {
        val dangers = listOf(danger(200.0, "speed_breaker"), danger(400.0))
        assertEquals(listOf("pothole Full"), choice().ride(dangers, muted = sampleTypes.keys).short())
    }

    @Test
    fun an_unknown_or_switched_off_type_is_silent() {
        val off = mapOf("pothole" to sampleTypes.getValue("pothole").copy(on = false))
        assertEquals(null, choice().at(0.0, 40.0, listOf(danger(100.0)), types = off))
        assertEquals(null, choice().at(0.0, 40.0, listOf(danger(100.0, "new_type"))))
    }

    @Test
    fun an_unsure_position_or_direction_is_silent() {
        val hole = listOf(danger(100.0))
        val choice = choice()
        assertEquals(null, choice.at(0.0, 40.0, hole, isSteady = false))
        assertEquals(null, choice.at(0.0, 40.0, hole, direction = null))
        assertEquals(WarningKind.Full, choice.at(0.0, 40.0, hole)?.kind)
    }

    @Test
    fun the_rules_come_from_the_settings() {
        assertEquals(sampleChoiceRules, ChoiceRules.from(builtInSettings()))
        assertEquals(
            false,
            ChoiceRules.from(builtInSettings(mapOf("warning.late_vibration" to "false"))).vibratesWhenLate,
        )
    }
}
