package platform.app.joining

import kotlinx.datetime.DateTimeUnit
import kotlinx.datetime.LocalDate
import kotlinx.datetime.plus
import kotlinx.serialization.Serializable

private const val FIXED_STEPS = 3

enum class RiderState { Open, Waiting, Refused, Approved, Stopped }

enum class StepState { Missing, Given, Waiting, Refused, Ended, Accepted }

enum class PaperState { Given, Waiting, Accepted, Refused, Replaced }

@Serializable
data class OwnVehicle(
    val id: String,
    val kind: String,
    val brand: String,
    val model: String,
    val color: String,
    val year: Int,
    val plate: String,
    val isOwn: Boolean = true,
    val isInUse: Boolean = false,
)

@Serializable
data class PaperRefusal(
    val reason: String,
    val note: String? = null,
)

@Serializable
data class OwnPaper(
    val id: String,
    val kind: String,
    val vehicleId: String? = null,
    val state: PaperState = PaperState.Given,
    val lastDay: LocalDate? = null,
    val refusal: PaperRefusal? = null,
)

@Serializable
data class PaperStep(
    val paper: String,
    val state: StepState,
    val neededFrom: LocalDate? = null,
    val lastDay: LocalDate? = null,
    val hasNewer: Boolean = false,
) {
    val isGiven: Boolean get() = state in setOf(StepState.Given, StepState.Waiting, StepState.Accepted)

    fun isDone(today: LocalDate): Boolean = isGiven || isLater(today)

    fun isLater(today: LocalDate): Boolean = neededFrom != null && neededFrom > today

    fun endsSoon(
        today: LocalDate,
        days: Int,
    ): Boolean =
        state == StepState.Accepted && !hasNewer && lastDay != null && lastDay <= today.plus(days, DateTimeUnit.DAY)
}

@Serializable
data class OwnRider(
    val city: String,
    val name: String,
    val invitedBy: String? = null,
    val state: RiderState = RiderState.Open,
    val reason: String? = null,
    val hasPassedLesson: Boolean = false,
    val vehicles: List<OwnVehicle> = emptyList(),
    val papers: List<OwnPaper> = emptyList(),
    val steps: List<PaperStep> = emptyList(),
    val goodUntil: LocalDate? = null,
) {
    val vehicle: OwnVehicle? get() = vehicles.find { it.isInUse }

    val canSend: Boolean get() = state == RiderState.Open || state == RiderState.Refused

    fun vehicleOf(kind: PaperKind): String? = vehicle?.id?.takeIf { kind.of == PaperOwner.Vehicle }

    fun refusalOf(kind: PaperKind): PaperRefusal? =
        papers
            .find {
                it.kind == kind.key && it.vehicleId ==
                    vehicleOf(
                        kind,
                    ) && it.state == PaperState.Refused
            }?.refusal

    fun countSteps(): Int = steps.size + FIXED_STEPS

    fun countDone(today: LocalDate): Int =
        1 + listOf(vehicle != null, hasPassedLesson).count { it } + steps.count { it.isDone(today) }

    fun findEnding(
        today: LocalDate,
        days: Int,
    ): List<PaperStep> = steps.filter { it.endsSoon(today, days) }

    fun isReady(today: LocalDate): Boolean = vehicle != null && countDone(today) == countSteps()
}

@Serializable
data class OwnRiderAnswer(
    val rider: OwnRider? = null,
)

@Serializable
data class OwnPerson(
    val name: String? = null,
    val isChecked: Boolean = false,
    val nationalId: OwnPaper? = null,
)
