package platform.app.shell

import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.heightIn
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
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import org.jetbrains.compose.resources.DrawableResource
import org.jetbrains.compose.resources.painterResource
import platform.app.Device
import platform.app.Parts
import platform.app.account.AccountPage
import platform.app.collecting.CollectCard
import platform.app.collecting.VisitCard
import platform.app.maps.MapPage
import platform.app.reporting.ReportButton
import platform.app.reporting.ReportPage
import platform.app.reporting.ReportState
import platform.app.resources.Res
import platform.app.resources.tab_account
import platform.app.resources.tab_map
import platform.app.resources.tab_settings
import platform.app.riding.RideCard
import platform.app.riding.WrongWarningList
import platform.app.settings.SettingsPage
import platform.app.signals.WrittenWarning
import platform.app.support.Notices
import platform.app.texts.LocalTexts

enum class Tab(
    val title: String,
    val icon: DrawableResource,
) {
    Map("app.map", Res.drawable.tab_map),
    Account("app.account", Res.drawable.tab_account),
    Settings("app.settings", Res.drawable.tab_settings),
}

private const val MOST_ABOVE_MAP = 0.6f

@Composable
fun Shell(
    device: Device,
    parts: Parts,
    language: String,
) {
    var tab by rememberSaveable { mutableStateOf(Tab.Map) }
    var isReporting by rememberSaveable { mutableStateOf(false) }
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
        floatingActionButton = {
            if (tab == Tab.Map && !isReporting) {
                ReportButton { isReporting = true }
            }
        },
    ) { space ->
        val settings by parts.settings.values.collectAsState()

        Column(Modifier.fillMaxSize().padding(space)) {
            WrittenWarning(parts.signals, settings)
            Notices(device, parts, settings)

            pages.SaveableStateProvider(tab.name) {
                when (tab) {
                    Tab.Map -> {
                        if (isReporting) {
                            ReportPage(device, parts, settings, language) { isReporting = false }
                        } else {
                            BoxWithConstraints {
                                val most = maxHeight * MOST_ABOVE_MAP

                                Column {
                                    Column(Modifier.heightIn(max = most).verticalScroll(rememberScrollState())) {
                                        RideCard(device, parts, settings, language)
                                        CollectCard(parts, settings, language)
                                        VisitCard(device, parts, settings, language)
                                        WrongWarningList(parts, language)
                                        ReportState(device, parts) { tab = Tab.Account }
                                    }
                                    MapPage(device, parts, settings, language)
                                }
                            }
                        }
                    }

                    Tab.Account -> {
                        Page(tab.title) { AccountPage(parts, language) }
                    }

                    Tab.Settings -> {
                        Page(tab.title) { SettingsPage(device, parts, language) }
                    }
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
