package platform.app.riding

import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import platform.app.Parts
import platform.app.looks.Looks
import platform.app.looks.parts.Action
import platform.app.looks.parts.Figure
import platform.app.looks.parts.Figures
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Help
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Words
import platform.app.texts.LocalTexts

@Composable
fun RideNotesPage(
    parts: Parts,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val rides by parts.passes.rides.collectAsState()

    Page(
        title = texts.write("app.ride_notes"),
        help = texts.write("app.ride_notes_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        rides.filter { it.passes.isNotEmpty() }.reversed().forEach { ride ->
            OneRide(ride, texts.writeAgo(parts.warnings.now() - ride.startedAt))
        }
    }
}

@Composable
internal fun OneRide(
    passes: RidePasses,
    ago: String,
    isJudged: Boolean = true,
) {
    val ride = passes.summarize()
    val texts = LocalTexts.current

    Panel {
        GroupTitle(texts.write("app.ride_started", mapOf("ago" to ago)))
        Figures(
            listOf(
                Figure(ride.warnings.toString(), texts.write("app.count_warnings")),
                Figure(ride.missed.toString(), texts.write("app.count_missed")),
                Figure(ride.rightlySilent.toString(), texts.write("app.count_silent")),
            ),
        )
        if (isJudged) {
            Words(
                texts.write(
                    "app.warnings_judged",
                    mapOf("right" to ride.right, "wrong" to ride.wrong, "unchecked" to ride.unchecked),
                ),
            )
        }
        ride.silent.forEach { (reason, count) ->
            Help(texts.write("app.silent_${reason.name.lowercase()}", mapOf("count" to count)))
        }
    }
}
