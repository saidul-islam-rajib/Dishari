package platform.app.riding

import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import platform.app.connection.PhoneSystem
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.Words
import platform.app.texts.LocalTexts

enum class SelfStart { On, NotAllowed, NotPossible }

interface RideBackground {
    val selfStart: StateFlow<SelfStart>

    fun refresh()

    fun askSelfStart()

    fun keepReady()

    fun rest()
}

object NoBackground : RideBackground {
    override val selfStart = MutableStateFlow(SelfStart.NotPossible)

    override fun refresh() = Unit

    override fun askSelfStart() = Unit

    override fun keepReady() = Unit

    override fun rest() = Unit
}

@Composable
fun SelfStartChoice(
    background: RideBackground,
    system: PhoneSystem,
) {
    val texts = LocalTexts.current
    val state by background.selfStart.collectAsState()

    Group(texts.write("app.self_start")) {
        Words(texts.write("app.self_start_${state.name.lowercase()}"))

        if (state != SelfStart.NotPossible) {
            Help(texts.write("app.self_start_${system.header}"))
        }

        if (state == SelfStart.NotAllowed) {
            ActionButton(texts.write("app.self_start_ask"), background::askSelfStart, kind = ButtonKind.Quiet)
        }
    }
}
