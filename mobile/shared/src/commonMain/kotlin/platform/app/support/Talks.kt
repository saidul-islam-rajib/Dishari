package platform.app.support

import kotlinx.serialization.Serializable
import platform.app.connection.Problem
import kotlin.time.Instant

enum class TalkKind(
    val icon: String,
) {
    Hurt("siren"),
    Safety("shield-check"),
    Danger("triangle-alert"),
    Account("circle-user-round"),
    App("smartphone"),
    Fake("shield-check"),
    Other("message-circle"),
    Ride("motorbike"),
    ;

    companion object {
        val asked = entries - Ride
    }
}

enum class TalkState { Open, Answered, Closed }

@Serializable
data class TalkFacts(
    val id: String,
    val number: Long,
    val kind: TalkKind,
    val state: TalkState,
    val openedAt: Instant,
    val changedAt: Instant,
    val wantsCall: Boolean = false,
    val inCharge: String? = null,
    val answerBy: Instant? = null,
    val canGoOn: Boolean = true,
)

@Serializable
data class TalkMessage(
    val id: String,
    val text: String,
    val at: Instant,
    val isFromTeam: Boolean = false,
    val name: String? = null,
)

@Serializable
data class Talk(
    val ticket: TalkFacts,
    val messages: List<TalkMessage>,
)

@Serializable
data class TalkStart(
    val kind: TalkKind,
    val wantsCall: Boolean,
)

@Serializable
data class WaitingWords(
    val id: String,
    val talkId: String,
    val text: String,
    val writtenAt: Instant,
    val start: TalkStart? = null,
    val owner: String? = null,
    val problems: List<Problem> = emptyList(),
)

@Serializable
internal data class NewTalk(
    val id: String,
    val kind: TalkKind,
    val text: String,
    val wantsCall: Boolean,
)

@Serializable
internal data class MoreWords(
    val id: String,
    val messageId: String,
    val text: String,
)

@Serializable
internal data class OneTalk(
    val id: String,
)
