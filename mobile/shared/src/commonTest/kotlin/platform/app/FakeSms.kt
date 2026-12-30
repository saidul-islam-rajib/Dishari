package platform.app

import kotlinx.coroutines.flow.MutableStateFlow
import platform.app.emergency.PhoneSms
import platform.app.emergency.ReadyMessage
import platform.app.emergency.SmsRight

class FakeSms(
    start: SmsRight = SmsRight.NotAsked,
) : PhoneSms {
    val sent = mutableListOf<Pair<String, String>>()
    val opened = mutableListOf<Pair<List<String>, String>>()
    val unreachable = mutableSetOf<String>()
    var answer = ReadyMessage.Unknown

    override val right = MutableStateFlow(start)

    override fun ask() {
        right.value = SmsRight.Given
    }

    override suspend fun send(
        number: String,
        text: String,
    ): Boolean {
        if (number in unreachable) return false
        sent += number to text
        return true
    }

    override suspend fun open(
        numbers: List<String>,
        text: String,
    ): ReadyMessage {
        opened += numbers to text
        return answer
    }
}
