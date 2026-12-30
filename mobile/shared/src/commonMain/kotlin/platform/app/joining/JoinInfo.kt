package platform.app.joining

import kotlinx.serialization.Serializable
import platform.app.texts.DEFAULT_LANGUAGE

const val IDENTITY = "identity"

internal fun <T> Map<String, T>.pick(language: String): T? = this[language] ?: this[DEFAULT_LANGUAGE]

@Serializable
data class PaperWords(
    val name: String,
    val help: String = "",
)

@Serializable
data class PaperKind(
    val key: String,
    val of: PaperOwner = PaperOwner.Person,
    val pictures: List<String> = emptyList(),
    val number: String? = null,
    val hasLastDay: Boolean = false,
    val texts: Map<String, PaperWords> = emptyMap(),
) {
    fun nameIn(language: String): String = texts.pick(language)?.name ?: key

    fun helpIn(language: String): String = texts.pick(language)?.help.orEmpty()
}

enum class PaperOwner { Person, Vehicle }

@Serializable
data class OfferedVehicle(
    val vehicle: String,
)

@Serializable
data class RefusalReason(
    val key: String,
    val texts: Map<String, String> = emptyMap(),
)

@Serializable
data class JoinInfo(
    val cities: List<String> = emptyList(),
    val proof: String = "",
    val papers: List<PaperKind> = emptyList(),
    val vehicles: List<OfferedVehicle> = emptyList(),
    val refusals: List<RefusalReason> = emptyList(),
    val workPhotoRefusals: List<RefusalReason> = emptyList(),
) {
    fun paper(key: String): PaperKind = papers.find { it.key == key } ?: PaperKind(key)

    fun explain(
        refusal: PaperRefusal,
        language: String,
    ): String = explain(refusals, refusal.reason, refusal.note, language)

    fun explain(
        photo: WorkPhoto,
        language: String,
    ): String = explain(workPhotoRefusals, photo.refusal, photo.refusalNote, language)

    private fun explain(
        known: List<RefusalReason>,
        reason: String?,
        note: String?,
        language: String,
    ): String = listOfNotNull(known.find { it.key == reason }?.texts?.pick(language), note).joinToString(" ")
}
