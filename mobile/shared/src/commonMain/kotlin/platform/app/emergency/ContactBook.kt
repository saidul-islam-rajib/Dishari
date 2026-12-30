package platform.app.emergency

import io.ktor.client.request.HttpRequestBuilder
import kotlinx.coroutines.flow.StateFlow
import kotlinx.serialization.Serializable
import kotlinx.serialization.builtins.ListSerializer
import platform.app.account.AccountCopy
import platform.app.account.Session
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import platform.app.connection.read
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.uuid.Uuid

private const val CONTACTS = "contacts"

enum class ContactState { Waiting, Agreed, Stopped }

@Serializable
data class EmergencyContact(
    val id: String,
    val name: String,
    val number: String,
    val state: ContactState,
    val hasOpenCode: Boolean = false,
)

@Serializable
private data class NewContact(
    val id: String,
    val name: String,
    val number: String,
    val language: String,
)

@Serializable
private data class AskAgain(
    val id: String,
    val language: String,
)

@Serializable
private data class GivenCode(
    val id: String,
    val code: String,
)

@Serializable
private data class OneContact(
    val id: String,
)

class ContactBook(
    safeStorage: Storage,
    private val session: Session,
    retrySeconds: Int,
) {
    private val copy =
        AccountCopy(
            Saved(safeStorage, "emergency-contacts", ListSerializer(EmergencyContact.serializer())),
            emptyList(),
            session,
            retrySeconds,
        ) { session.send(CONTACTS, SUPPORT).read() }

    private val ids = mutableMapOf<String, String>()

    val all: StateFlow<List<EmergencyContact>> = copy.now

    suspend fun keepFresh() = copy.keepFresh()

    suspend fun refresh() = copy.refresh()

    suspend fun ask(
        name: String,
        number: String,
        language: String,
    ) {
        val id = ids.getOrPut(number.trim()) { Uuid.random().toString() }
        change("") { json(NewContact(id, name.trim(), number.trim(), language)) }
        ids.clear()
    }

    suspend fun askAgain(
        contact: EmergencyContact,
        language: String,
    ) = change("/ask-again") { json(AskAgain(contact.id, language)) }

    suspend fun agree(
        contact: EmergencyContact,
        code: String,
    ) = change("/agree") { json(GivenCode(contact.id, code.trim())) }

    suspend fun remove(contact: EmergencyContact) {
        send("/remove") { json(OneContact(contact.id)) }
        copy.keep(all.value.filterNot { it.id == contact.id })
    }

    private suspend fun change(
        step: String,
        fill: HttpRequestBuilder.() -> Unit,
    ) {
        val changed: EmergencyContact = send(step, fill).read()
        copy.keep((all.value.filterNot { it.id == changed.id } + changed).sortedBy { it.name })
    }

    private suspend fun send(
        step: String,
        fill: HttpRequestBuilder.() -> Unit,
    ) = try {
        session.send(CONTACTS + step, SUPPORT, fill)
    } catch (refusal: ServerRefusal) {
        if (!refusal.isOffline) copy.tryRefresh()
        throw refusal
    }
}
