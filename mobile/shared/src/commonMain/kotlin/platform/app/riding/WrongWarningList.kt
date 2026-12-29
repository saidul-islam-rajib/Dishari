package platform.app.riding

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import platform.app.Parts
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import kotlin.time.Duration

private const val SHOWN_AT_FIRST = 3
private const val LONGEST_IN_MINUTES = 90

@Composable
fun WrongWarningList(
    parts: Parts,
    language: String,
) {
    val texts = LocalTexts.current
    val notes by parts.warnings.notes.collectAsState()
    val recent = remember(notes) { parts.warnings.recent() }
    var showsAll by rememberSaveable { mutableStateOf(false) }

    val ride by parts.rides.now.collectAsState()

    if (recent.isEmpty() || ride != null) return

    Column(
        Modifier.fillMaxWidth().padding(horizontal = 24.dp, vertical = 8.dp),
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        Text(
            texts.write("app.last_warnings"),
            Modifier.semantics { heading() },
            style = MaterialTheme.typography.titleMedium,
        )
        recent.take(if (showsAll) recent.size else SHOWN_AT_FIRST).forEach { OneWarning(parts, it, language) }

        if (!showsAll && recent.size > SHOWN_AT_FIRST) {
            TextButton({ showsAll = true }) {
                Text(texts.write("app.warnings_all", mapOf("count" to recent.size)))
            }
        }
    }
}

@Composable
private fun OneWarning(
    parts: Parts,
    warning: GivenWarning,
    language: String,
) {
    val texts = LocalTexts.current
    val map by parts.holeMap.copy.collectAsState()
    val session by parts.session.state.collectAsState()
    val name = parts.guide.nameOf(warning.type, map, language)
    val shown = texts.writeAgo(name, parts.warnings.now() - warning.at)

    if (warning.isWrong) {
        Text(
            shown + "\n" + texts.write(if (session.isSignedIn) "app.warning_checked" else "app.warning_needs_account"),
            Modifier.semantics { liveRegion = LiveRegionMode.Polite },
        )
        return
    }

    Row(
        Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(shown, Modifier.weight(1f))
        OutlinedButton(
            { parts.warnings.callWrong(warning) },
            Modifier.semantics {
                contentDescription = texts.write("app.warning_wrong_named", mapOf("warning" to shown))
            },
        ) { Text(texts.write("app.warning_wrong")) }
    }
}

private fun Texts.writeAgo(
    name: String,
    passed: Duration,
): String {
    val minutes = passed.inWholeMinutes.coerceAtLeast(0)
    return if (minutes <= LONGEST_IN_MINUTES) {
        write("app.warned_minutes_ago", mapOf("name" to name, "minutes" to minutes))
    } else {
        write("app.warned_hours_ago", mapOf("name" to name, "hours" to passed.inWholeHours))
    }
}
