package platform.app.agreements

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.serialization.Serializable
import platform.app.files.AppFiles
import platform.app.files.tolerantJson
import platform.app.storage.Saved
import platform.app.storage.Storage
import platform.app.texts.DEFAULT_LANGUAGE
import kotlin.time.Clock
import kotlin.time.Instant
import kotlin.uuid.Uuid

const val LOCATION = "location"

enum class AgreementKind { Notice, Consent, Terms }

@Serializable
data class Agreement(
    val key: String,
    val kind: AgreementKind,
    val version: Int,
    val types: List<String> = emptyList(),
    val permission: String? = null,
)

@Serializable
data class Answer(
    val answerId: String,
    val key: String,
    val version: Int,
    val accepted: Boolean,
    val language: String,
    val answeredAt: Instant,
    val sent: Boolean = false,
)

@Serializable
data class GivenAnswers(
    val all: List<Answer> = emptyList(),
) {
    fun isAccepted(key: String): Boolean = find(key)?.accepted == true

    fun accepts(agreement: Agreement): Boolean = isAccepted(agreement.key) && !needs(agreement)

    fun needs(agreement: Agreement): Boolean = find(agreement.key)?.version != agreement.version

    fun find(key: String): Answer? = all.lastOrNull { it.key == key }

    fun add(answer: Answer): GivenAnswers = GivenAnswers(all.filter { it.key != answer.key || !it.sent } + answer)

    fun repeat(nextId: () -> String): GivenAnswers =
        GivenAnswers(all.filter { find(it.key) == it }.map { it.copy(answerId = nextId(), sent = false) })

    fun markSent(ids: Set<String>): GivenAnswers {
        val marked = all.map { if (it.answerId in ids) it.copy(sent = true) else it }
        return GivenAnswers(marked.filter { answer -> !answer.sent || marked.last { it.key == answer.key } == answer })
    }
}

class Answers(
    storage: Storage,
    private val now: () -> Instant = Clock.System::now,
) {
    private val saved = Saved(storage, "answers", GivenAnswers.serializer())
    private val current = MutableStateFlow(saved.read() ?: GivenAnswers())

    val given: StateFlow<GivenAnswers> = current.asStateFlow()

    fun give(
        agreement: Agreement,
        accepted: Boolean,
        language: String,
    ) = keep(
        current.value.add(
            Answer(Uuid.random().toString(), agreement.key, agreement.version, accepted, language, now()),
        ),
    )

    fun markSent(ids: Set<String>) = keep(current.value.markSent(ids))

    fun repeatForNewAccount() = keep(current.value.repeat { Uuid.random().toString() })

    private fun keep(next: GivenAnswers) {
        saved.write(next)
        current.value = next
    }
}

data class Document(
    val title: String,
    val parts: List<Part>,
) {
    data class Part(
        val text: String,
        val isPoint: Boolean,
    )

    companion object {
        private const val TITLE = "# "
        private const val POINT = "- "

        fun parse(text: String): Document {
            val lines = text.lines().map(String::trim).filter(String::isNotEmpty)
            return Document(
                title = lines.first().removePrefix(TITLE),
                parts = lines.drop(1).map { Part(it.removePrefix(POINT), it.startsWith(POINT)) },
            )
        }
    }
}

class Agreements(
    private val files: AppFiles,
    val all: List<Agreement>,
) {
    val firstUse: List<Agreement> = all.filter { it.kind != AgreementKind.Terms && it.types.isEmpty() }

    suspend fun read(
        key: String,
        language: String,
    ): Document =
        Document.parse(
            try {
                files.read("agreements/$language/$key.md")
            } catch (missing: Exception) {
                if (language == DEFAULT_LANGUAGE) throw missing
                files.read("agreements/$DEFAULT_LANGUAGE/$key.md")
            },
        )
}

suspend fun AppFiles.readAgreements(): Agreements =
    Agreements(this, tolerantJson.decodeFromString(read("agreements/agreements.json")))
