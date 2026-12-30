package platform.app.emergency

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.filterNotNull
import kotlinx.coroutines.flow.map
import kotlinx.serialization.Serializable
import platform.app.account.Session
import platform.app.storage.Saved
import platform.app.storage.Storage

const val MEDICAL_ICON = "heart-pulse"

enum class BloodGroup {
    Unknown,
    APositive,
    ANegative,
    BPositive,
    BNegative,
    AbPositive,
    AbNegative,
    OPositive,
    ONegative,
}

@Serializable
data class MedicalCard(
    val name: String = "",
    val blood: BloodGroup = BloodGroup.Unknown,
    val allergies: String = "",
    val medicines: String = "",
    val owner: String? = null,
) {
    val isEmpty: Boolean
        get() = blood == BloodGroup.Unknown && allergies.isBlank() && medicines.isBlank()

    fun tidy() = copy(name = name.trim(), allergies = allergies.trim(), medicines = medicines.trim())
}

class MedicalBook(
    safeStorage: Storage,
    private val session: Session,
) {
    private val saved = Saved(safeStorage, "medical-card", MedicalCard.serializer())
    private val kept = MutableStateFlow(saved.read())

    val card: StateFlow<MedicalCard?> = kept.asStateFlow()

    fun keep(card: MedicalCard) {
        val owner = findAccount() ?: kept.value?.owner
        write(card.tidy().takeUnless { it.isEmpty }?.copy(owner = owner))
    }

    fun delete() = write(null)

    suspend fun keepClean() =
        session.state
            .map { it.account?.id }
            .distinctUntilChanged()
            .filterNotNull()
            .collect { account ->
                val card = kept.value
                if (card != null) write(card.takeIf { it.owner == null || it.owner == account }?.copy(owner = account))
            }

    private fun findAccount() =
        session.state.value.account
            ?.id

    private fun write(card: MedicalCard?) {
        saved.write(card)
        kept.value = card
    }
}

fun isHelpNeeded(
    crash: StateFlow<CrashStep?>,
    shake: StateFlow<CrashStep?>,
): Flow<Boolean> = combine(crash, shake) { first, second -> first != null || second != null }.distinctUntilChanged()
