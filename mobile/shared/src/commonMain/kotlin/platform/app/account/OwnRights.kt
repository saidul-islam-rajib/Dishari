package platform.app.account

import kotlinx.coroutines.flow.StateFlow
import kotlinx.serialization.builtins.SetSerializer
import kotlinx.serialization.builtins.serializer
import platform.app.connection.read
import platform.app.storage.Saved
import platform.app.storage.Storage

class OwnRights(
    storage: Storage,
    session: Session,
    retrySeconds: Int,
) {
    private val copy =
        AccountCopy(
            Saved(storage, "own-rights", SetSerializer(String.serializer())),
            emptySet(),
            session,
            retrySeconds,
        ) { session.send("account/permissions").read() }

    val all: StateFlow<Set<String>> = copy.now

    suspend fun keepFresh() = copy.keepFresh()
}
