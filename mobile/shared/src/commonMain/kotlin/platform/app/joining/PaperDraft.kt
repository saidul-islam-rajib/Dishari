package platform.app.joining

import kotlinx.datetime.LocalDate
import kotlinx.serialization.Serializable
import platform.app.shared.TypedDay
import kotlin.uuid.Uuid

@Serializable
data class TakenPicture(
    val name: String,
    val id: String = Uuid.random().toString(),
    val isSent: Boolean = false,
)

@Serializable
data class PaperDraft(
    val kind: String,
    val vehicleId: String? = null,
    val owner: String? = null,
    val id: String = Uuid.random().toString(),
    val wasTried: Boolean = false,
    val name: String = "",
    val number: String = "",
    val lastDay: TypedDay = TypedDay(),
    val pictures: Map<String, TakenPicture> = emptyMap(),
) {
    fun isFor(
        kind: String,
        vehicleId: String?,
    ): Boolean = this.kind == kind && this.vehicleId == vehicleId

    fun isFull(kind: PaperKind): Boolean =
        pictures.keys.containsAll(kind.pictures) &&
            (kind.number == null || number.isNotBlank()) &&
            (!kind.hasLastDay || lastDay.isFilled)
}

@Serializable
internal data class SidePicture(
    val side: String,
    val picture: String,
)

@Serializable
internal data class GivenPaper(
    val id: String,
    val kind: String,
    val vehicleId: String?,
    val name: String?,
    val number: String?,
    val lastDay: LocalDate?,
    val pictures: List<SidePicture>,
)
