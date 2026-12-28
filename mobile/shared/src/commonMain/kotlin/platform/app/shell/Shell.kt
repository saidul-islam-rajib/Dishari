package platform.app.shell

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import org.jetbrains.compose.resources.DrawableResource
import org.jetbrains.compose.resources.painterResource
import platform.app.Device
import platform.app.Parts
import platform.app.account.AccountPage
import platform.app.maps.MapPage
import platform.app.resources.Res
import platform.app.resources.tab_account
import platform.app.resources.tab_map
import platform.app.resources.tab_settings
import platform.app.settings.SettingsPage
import platform.app.texts.LocalTexts

enum class Tab(
    val title: String,
    val icon: DrawableResource,
) {
    Map("app.map", Res.drawable.tab_map),
    Account("app.account", Res.drawable.tab_account),
    Settings("app.settings", Res.drawable.tab_settings),
}

@Composable
fun Shell(
    device: Device,
    parts: Parts,
    language: String,
) {
    var tab by rememberSaveable { mutableStateOf(Tab.Map) }
    val pages = rememberSaveableStateHolder()
    val texts = LocalTexts.current

    Scaffold(
        bottomBar = {
            NavigationBar {
                Tab.entries.forEach { entry ->
                    NavigationBarItem(
                        selected = entry == tab,
                        onClick = { tab = entry },
                        icon = { Icon(painterResource(entry.icon), contentDescription = null) },
                        label = { Text(texts.write(entry.title)) },
                    )
                }
            }
        },
    ) { space ->
        val settings by parts.settings.values.collectAsState()
        val isConnected by parts.server.isConnected.collectAsState()

        Column(Modifier.fillMaxSize().padding(space)) {
            if (!isConnected) {
                Text(
                    texts.write("app.offline"),
                    Modifier
                        .fillMaxWidth()
                        .background(MaterialTheme.colorScheme.secondaryContainer)
                        .padding(16.dp)
                        .semantics { liveRegion = LiveRegionMode.Polite },
                    color = MaterialTheme.colorScheme.onSecondaryContainer,
                )
            }

            pages.SaveableStateProvider(tab.name) {
                when (tab) {
                    Tab.Map -> MapPage(device, settings, emptyList())
                    Tab.Account -> Page(tab.title) { AccountPage(parts, language) }
                    Tab.Settings -> Page(tab.title) { SettingsPage(device, parts, language) }
                }
            }
        }
    }
}

@Composable
private fun Page(
    title: String,
    content: @Composable () -> Unit,
) = Column(
    Modifier
        .fillMaxSize()
        .verticalScroll(rememberScrollState())
        .padding(24.dp),
) {
    val texts = LocalTexts.current

    Text(texts.write(title), Modifier.semantics { heading() }, style = MaterialTheme.typography.headlineMedium)
    Text(texts.write("${title}_help"), Modifier.padding(vertical = 12.dp))
    content()
}
