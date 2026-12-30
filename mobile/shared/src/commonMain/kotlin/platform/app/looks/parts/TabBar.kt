package platform.app.looks.parts

import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.gestures.waitForUpOrCancellation
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.PointerEventTimeoutCancellationException
import androidx.compose.ui.input.pointer.pointerInput
import platform.app.looks.Looks
import platform.app.looks.Symbol
import kotlin.time.Duration

data class BarButton(
    val name: String,
    val icon: String,
    val run: () -> Unit,
)

data class BarHold<T>(
    val time: Duration,
    val run: (T) -> Unit,
)

private fun Modifier.onHold(
    time: Duration,
    run: () -> Unit,
) = pointerInput(time) {
    awaitEachGesture {
        awaitFirstDown(requireUnconsumed = false, pass = PointerEventPass.Initial)
        val isHeld =
            try {
                withTimeout(time.inWholeMilliseconds) { waitForUpOrCancellation(PointerEventPass.Initial) }
                false
            } catch (_: PointerEventTimeoutCancellationException) {
                true
            }
        if (isHeld) run()
    }
}

@Composable
fun <T> TabBar(
    tabs: List<T>,
    chosen: T,
    name: (T) -> String,
    icon: (T) -> String,
    alarm: BarButton? = null,
    hold: BarHold<T>? = null,
    onChoose: (T) -> Unit,
) = NavigationBar(containerColor = Looks.colors.card) {
    tabs.forEach { tab ->
        NavigationBarItem(
            selected = tab == chosen,
            onClick = { onChoose(tab) },
            modifier = if (hold == null) Modifier else Modifier.onHold(hold.time) { hold.run(tab) },
            icon = { Symbol(icon(tab)) },
            label = { Text(name(tab), style = MaterialTheme.typography.titleSmall) },
            colors =
                NavigationBarItemDefaults.colors(
                    selectedIconColor = Looks.colors.main,
                    selectedTextColor = Looks.colors.main,
                    indicatorColor = Looks.colors.mainSoft,
                    unselectedIconColor = Looks.colors.soft,
                    unselectedTextColor = Looks.colors.soft,
                ),
        )
    }
    alarm?.let {
        NavigationBarItem(
            selected = false,
            onClick = it.run,
            icon = { Symbol(it.icon) },
            label = { Text(it.name, style = MaterialTheme.typography.titleSmall) },
            colors =
                NavigationBarItemDefaults.colors(
                    unselectedIconColor = Looks.colors.bad,
                    unselectedTextColor = Looks.colors.bad,
                ),
        )
    }
}
