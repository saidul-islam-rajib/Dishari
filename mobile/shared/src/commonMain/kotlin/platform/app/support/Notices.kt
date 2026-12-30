package platform.app.support

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.platform.UriHandler
import platform.app.Device
import platform.app.Parts
import platform.app.accident.AidReminder
import platform.app.accident.findAidReminder
import platform.app.accident.toDay
import platform.app.looks.Looks
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Tone
import platform.app.settings.SettingValues
import platform.app.shared.explainPause
import platform.app.texts.LocalTexts
import kotlin.time.Clock

@Composable
fun Notices(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    modifier: Modifier = Modifier,
) {
    val texts = LocalTexts.current
    val links = LocalUriHandler.current
    val isConnected by parts.server.isConnected.collectAsState()
    val isPaused by parts.server.isPaused.collectAsState()
    val update by parts.update.needed.collectAsState()
    val ride by parts.rides.now.collectAsState()
    val hasNews by device.parts.isNews.collectAsState()
    val store = settings.text("apps.store_${device.system.header}")

    val isLate = update != null && ride == null
    val showsNews = hasNews && ride == null
    val reports by parts.accidents.reports.collectAsState(emptyList())
    val hasAid = ride == null && reports.findAidReminder(settings, Clock.System.now().toDay()) != null

    if (isConnected && !isPaused && !isLate && !showsNews && !hasAid) return

    Column(
        modifier.fillMaxWidth().verticalScroll(rememberScrollState()).padding(Looks.spaces.small),
        verticalArrangement = Arrangement.spacedBy(Looks.spaces.small),
    ) {
        update?.takeIf { ride == null }?.let { lowest ->
            Notice(texts.write("app.update_needed", mapOf("version" to parts.app.version, "lowest" to lowest))) {
                if (store.isNotBlank()) {
                    ActionButton(texts.write("app.update"), { links.tryOpen(store) }, icon = "download")
                }
            }
        }

        if (isPaused) {
            Notice(
                "${texts.write("app.fault.paused")}\n${texts.explainPause(settings.text("apps.pause_ends"))}",
                tone = Tone.Info,
                icon = "wrench",
            )
        }

        if (!isConnected) {
            Notice(texts.write("app.offline"), tone = Tone.Warn, icon = "wifi-off")
        }

        if (hasAid) AidReminder(parts.accidents, settings)

        if (showsNews) {
            Notice(
                device.parts.missing
                    .map { texts.write(it.explain()) }
                    .joinToString("\n"),
            ) {
                ActionButton(texts.write("app.understood"), device.parts::markSeen, kind = ButtonKind.Quiet)
            }
        }
    }
}

internal fun UriHandler.tryOpen(address: String) {
    try {
        openUri(address)
    } catch (_: IllegalArgumentException) {
        return
    }
}

fun PhonePart.explain(): String = "app.missing_${name.lowercase()}"
