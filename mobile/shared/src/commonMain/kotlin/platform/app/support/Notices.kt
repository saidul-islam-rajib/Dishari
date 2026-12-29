package platform.app.support

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.platform.UriHandler
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import platform.app.Device
import platform.app.Parts
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts

@Composable
fun Notices(
    device: Device,
    parts: Parts,
    settings: SettingValues,
) {
    val texts = LocalTexts.current
    val links = LocalUriHandler.current
    val isConnected by parts.server.isConnected.collectAsState()
    val update by parts.update.needed.collectAsState()
    val ride by parts.rides.now.collectAsState()
    val hasNews by device.parts.isNews.collectAsState()
    val store = settings.text("apps.store_${device.system.header}")

    Column(Modifier.heightIn(max = 280.dp).verticalScroll(rememberScrollState())) {
        update?.takeIf { ride == null }?.let { lowest ->
            Notice(texts.write("app.update_needed", mapOf("version" to parts.app.version, "lowest" to lowest))) {
                if (store.isNotBlank()) {
                    OutlinedButton({ links.tryOpen(store) }) { Text(texts.write("app.update")) }
                }
            }
        }

        if (!isConnected) {
            Notice(texts.write("app.offline"))
        }

        if (hasNews && ride == null) {
            Notice(
                device.parts.missing
                    .map { texts.write(it.explain()) }
                    .joinToString("\n"),
            ) {
                OutlinedButton(device.parts::markSeen) { Text(texts.write("app.understood")) }
            }
        }
    }
}

private fun UriHandler.tryOpen(address: String) {
    try {
        openUri(address)
    } catch (_: IllegalArgumentException) {
        return
    }
}

fun PhonePart.explain(): String = "app.missing_${name.lowercase()}"

@Composable
private fun Notice(
    text: String,
    action: @Composable () -> Unit = {},
) = Column(
    Modifier
        .fillMaxWidth()
        .background(MaterialTheme.colorScheme.secondaryContainer)
        .padding(16.dp),
) {
    Text(
        text,
        Modifier.semantics { liveRegion = LiveRegionMode.Polite },
        color = MaterialTheme.colorScheme.onSecondaryContainer,
    )
    action()
}
