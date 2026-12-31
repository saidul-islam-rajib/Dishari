package platform.app.support

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import kotlinx.coroutines.flow.StateFlow
import kotlinx.serialization.Serializable
import kotlinx.serialization.builtins.ListSerializer
import platform.app.account.AccountCopy
import platform.app.account.Session
import platform.app.connection.read
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Tone
import platform.app.shared.ListLook
import platform.app.shared.rememberWork
import platform.app.storage.Saved
import platform.app.storage.Storage
import platform.app.texts.LocalTexts
import platform.app.texts.moment
import kotlin.time.Instant

private const val MESSAGES = "account/messages"
private const val SAVED_MESSAGES = "real-messages"
internal const val REAL_ICON = "shield-check"

@Serializable
data class RealMessage(
    val id: String,
    val kind: String,
    val channel: String,
    val sentAt: Instant,
)

class RealMessages(
    safeStorage: Storage,
    session: Session,
    retrySeconds: Int,
) {
    private val copy =
        AccountCopy(
            Saved(safeStorage, SAVED_MESSAGES, ListSerializer(RealMessage.serializer())),
            emptyList(),
            session,
            retrySeconds,
        ) { session.send(MESSAGES).read() }

    val list: StateFlow<List<RealMessage>> = copy.now

    suspend fun keepFresh() = copy.keepFresh()

    suspend fun look() = copy.refresh()
}

@Composable
fun RealMessagesPage(
    messages: RealMessages,
    talks: TalkBox,
    isSignedIn: Boolean,
    onAccount: () -> Unit,
    onTalk: (String) -> Unit,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val list by messages.list.collectAsState()

    Page(title = texts.write("app.real_messages"), back = Action(texts.write("app.back"), onClose)) {
        Notice(texts.write("app.never_asks_code"), tone = Tone.Warn, icon = REAL_ICON)

        if (!isSignedIn) {
            Help(texts.write("app.real_messages_sign_in"))
            ActionButton(texts.write("app.help_open_account"), onAccount, Modifier.fillMaxWidth())
            return@Page
        }
        val work = rememberWork()

        LaunchedEffect(Unit) { work.run(messages::look) }
        ActionButton(
            texts.write("app.report_fake"),
            { onTalk(talks.findOpen(TalkKind.Fake) ?: talks.ask(TalkKind.Fake, texts.write("app.fake_text"), false)) },
            Modifier.fillMaxWidth(),
            ButtonKind.Bad,
        )
        Help(texts.write("app.report_fake_help"))
        Group(texts.write("app.real_messages_list")) {
            ListLook(work, list.isEmpty(), texts.write("app.real_messages_none")) { work.start(messages::look) }
            RowList(list) { message ->
                ListRow(
                    texts.write("app.real_message.${message.kind}"),
                    help =
                        texts.write(
                            "app.real_message_when",
                            mapOf(
                                "way" to texts.write("app.way_${message.channel.lowercase()}"),
                                "moment" to texts.moment(message.sentAt),
                            ),
                        ),
                    lead = { IconBox(REAL_ICON) },
                )
            }
        }
        Help(texts.write("app.real_messages_not_listed"))
    }
}
