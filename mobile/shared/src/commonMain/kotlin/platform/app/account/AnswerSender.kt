package platform.app.account

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.serialization.Serializable
import platform.app.agreements.Answer
import platform.app.agreements.Answers
import platform.app.connection.ServerRefusal
import platform.app.connection.json
import kotlin.time.Duration.Companion.seconds

@Serializable
private data class SentAnswers(
    val answers: List<Answer>,
)

class AnswerSender(
    private val answers: Answers,
    private val session: Session,
    private val retrySeconds: () -> Int,
) {
    suspend fun keepSent() =
        combine(answers.given, session.state) { given, state ->
            given.all.filter { state.isSignedIn && !it.sent }
        }.collectLatest { waiting ->
            while (waiting.isNotEmpty() && !trySend(waiting)) {
                delay(retrySeconds().seconds)
            }
        }

    private suspend fun trySend(waiting: List<Answer>): Boolean {
        try {
            session.send("account/agreements") { json(SentAnswers(waiting)) }
        } catch (_: ServerRefusal) {
            return false
        }

        answers.markSent(waiting.map { it.answerId }.toSet())
        return true
    }
}
