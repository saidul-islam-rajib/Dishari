package platform.app.looks.parts

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import platform.app.looks.Looks
import platform.app.looks.Symbol

data class BarButton(
    val name: String,
    val icon: String,
    val run: () -> Unit,
)

@Composable
fun <T> TabBar(
    tabs: List<T>,
    chosen: T,
    name: (T) -> String,
    icon: (T) -> String,
    alarm: BarButton? = null,
    onChoose: (T) -> Unit,
) = NavigationBar(containerColor = Looks.colors.card) {
    tabs.forEach { tab ->
        NavigationBarItem(
            selected = tab == chosen,
            onClick = { onChoose(tab) },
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
