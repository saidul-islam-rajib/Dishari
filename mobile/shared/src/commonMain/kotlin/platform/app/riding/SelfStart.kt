package platform.app.riding

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import platform.app.connection.PhoneSystem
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

    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text(
            texts.write("app.self_start"),
            Modifier.semantics { heading() },
            style = MaterialTheme.typography.titleMedium,
        )
        Text(texts.write("app.self_start_${state.name.lowercase()}"))

        if (state != SelfStart.NotPossible) {
            Text(texts.write("app.self_start_${system.header}"))
        }

        if (state == SelfStart.NotAllowed) {
            OutlinedButton(background::askSelfStart) { Text(texts.write("app.self_start_ask")) }
        }
    }
}
