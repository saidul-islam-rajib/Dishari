package platform.app.shared

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch
import platform.app.connection.Problem
import platform.app.connection.ServerRefusal

class Work(
    private val scope: CoroutineScope,
) {
    var isBusy by mutableStateOf(false)
        private set

    var problems by mutableStateOf(emptyList<Problem>())
        private set

    var refusal by mutableStateOf<ServerRefusal?>(null)
        private set

    var hasWorked by mutableStateOf(false)
        private set

    fun start(action: suspend () -> Unit) {
        scope.launch { run(action) }
    }

    suspend fun run(action: suspend () -> Unit) {
        if (isBusy) return
        isBusy = true
        problems = emptyList()
        refusal = null

        try {
            action()
            hasWorked = true
        } catch (refused: ServerRefusal) {
            problems = refused.problems
            refusal = refused
        } finally {
            isBusy = false
        }
    }
}

@Composable
fun rememberWork(vararg keys: Any?): Work {
    val scope = rememberCoroutineScope()
    return remember(*keys) { Work(scope) }
}
