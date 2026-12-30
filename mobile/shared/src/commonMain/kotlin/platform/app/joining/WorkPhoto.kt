package platform.app.joining

import kotlinx.datetime.LocalDate
import kotlinx.serialization.Serializable

enum class WorkPhotoState { None, Waiting, Refused, Accepted }

@Serializable
data class WorkPhoto(
    val state: WorkPhotoState = WorkPhotoState.None,
    val goodUntil: LocalDate,
    val sendFrom: LocalDate,
    val needsHelmet: Boolean = false,
    val hasAgreed: Boolean = false,
    val refusal: String? = null,
    val refusalNote: String? = null,
) {
    fun isClosed(today: LocalDate): Boolean = goodUntil < today

    fun isAsked(today: LocalDate): Boolean = state != WorkPhotoState.Waiting && sendFrom <= today
}

@Serializable
data class WorkPhotoAnswer(
    val photo: WorkPhoto? = null,
)

@Serializable
internal data class SentWorkPhoto(
    val picture: String,
    val agrees: Boolean,
    val note: String?,
)

internal val WORK_PHOTO = PaperKind("work_photo", pictures = listOf("Front"))
