package platform.app.emergency

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow

enum class SmsRight { NotPossible, NotAsked, Refused, Given }

enum class ReadyMessage { Sent, Unknown, NotSent }

interface PhoneSms {
    val right: StateFlow<SmsRight>

    fun ask()

    suspend fun send(
        number: String,
        text: String,
    ): Boolean

    suspend fun open(
        numbers: List<String>,
        text: String,
    ): ReadyMessage
}

object NoSms : PhoneSms {
    override val right: StateFlow<SmsRight> = MutableStateFlow(SmsRight.NotPossible)

    override fun ask() = Unit

    override suspend fun send(
        number: String,
        text: String,
    ): Boolean = false

    override suspend fun open(
        numbers: List<String>,
        text: String,
    ): ReadyMessage = ReadyMessage.NotSent
}
