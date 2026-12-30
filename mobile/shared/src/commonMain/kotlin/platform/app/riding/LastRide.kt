package platform.app.riding

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import platform.app.Parts
import platform.app.looks.DangerSign
import platform.app.looks.Looks
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Group
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.RoundButton
import platform.app.looks.parts.RowList
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import kotlin.time.Duration

private const val SHOWN_AT_FIRST = 3
private const val LONGEST_IN_MINUTES = 90
private const val LONGEST_IN_HOURS = 48

@Composable
fun LastRide(
    parts: Parts,
    language: String,
    onNotes: () -> Unit,
) {
    val texts = LocalTexts.current
    val notes by parts.warnings.notes.collectAsState()
    val rides by parts.passes.rides.collectAsState()
    val recent = remember(notes) { parts.warnings.recent() }
    val hasPasses = rides.any { it.passes.isNotEmpty() }
    var showsAll by rememberSaveable { mutableStateOf(false) }

    val ride by parts.rides.now.collectAsState()

    if (ride != null || (recent.isEmpty() && !hasPasses)) return

    if (recent.isNotEmpty()) {
        Group(texts.write("app.last_warnings"), help = texts.write("app.last_warnings_help")) {
            RowList(recent.take(if (showsAll) recent.size else SHOWN_AT_FIRST)) { OneWarning(parts, it, language) }

            if (!showsAll && recent.size > SHOWN_AT_FIRST) {
                ActionButton(
                    texts.write("app.show_all", mapOf("count" to recent.size)),
                    { showsAll = true },
                    kind = ButtonKind.Plain,
                )
            }
        }
    }
    if (hasPasses) {
        ActionButton(texts.write("app.ride_notes"), onNotes, kind = ButtonKind.Quiet, icon = "list-checks")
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
    val ago = texts.writeAgo(parts.warnings.now() - warning.at)
    val named = mapOf("warning" to "$name, $ago")
    val help =
        when {
            warning.isRight -> "app.warning_was_right"
            !warning.isWrong -> null
            session.isSignedIn -> "app.warning_checked"
            else -> "app.warning_needs_account"
        }

    fun judge(verdict: Verdict) {
        if (verdict == Verdict.Wrong) parts.warnings.callWrong(warning) else parts.warnings.callRight(warning)
        parts.passes.judge(warning.dangers, verdict)
    }

    ListRow(
        name,
        help = listOfNotNull(ago, help?.let(texts::write)).joinToString("\n"),
        lead = { DangerSign(warning.type, name, Modifier.clearAndSetSemantics {}) },
        end = {
            if (help == null) {
                Row(horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
                    RoundButton("check", texts.write("app.warning_right_named", named), { judge(Verdict.Right) })
                    RoundButton("x", texts.write("app.warning_wrong_named", named), { judge(Verdict.Wrong) })
                }
            }
        },
    )
}

internal fun Texts.writeAgo(passed: Duration): String {
    val minutes = passed.inWholeMinutes.coerceAtLeast(0)
    val (key, count) =
        when {
            minutes < 1 -> "app.ago_now" to minutes
            minutes <= LONGEST_IN_MINUTES -> "app.ago_minutes" to minutes
            passed.inWholeHours <= LONGEST_IN_HOURS -> "app.ago_hours" to passed.inWholeHours
            else -> "app.ago_days" to passed.inWholeDays
        }
    return write(key, mapOf("count" to count))
}
