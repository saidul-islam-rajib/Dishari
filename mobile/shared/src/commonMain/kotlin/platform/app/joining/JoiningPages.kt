package platform.app.joining

import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import kotlinx.datetime.LocalDate
import platform.app.Device
import platform.app.Parts
import platform.app.accident.toDay
import platform.app.account.Problem
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Page
import platform.app.settings.SettingValues
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import kotlin.time.Clock

enum class JoiningPart(
    val icon: String,
) {
    Rider("motorbike"),
    Proof("id-card"),
}

@Composable
fun JoiningRows(
    book: RiderBook,
    onOpen: (JoiningPart) -> Unit,
) {
    val texts = LocalTexts.current
    val answer by book.rider.collectAsState()
    val person by book.person.collectAsState()
    val work by book.work.collectAsState()

    ListRow(
        texts.write("app.rider"),
        help = texts.write(describe(answer.rider, work.photo)),
        lead = { IconBox(JoiningPart.Rider.icon) },
        onClick = { onOpen(JoiningPart.Rider) },
    )
    ListRow(
        texts.write("app.proof"),
        help = texts.write(if (person.isChecked) "app.proof_checked" else "app.proof_row_help"),
        lead = { IconBox(JoiningPart.Proof.icon) },
        onClick = { onOpen(JoiningPart.Proof) },
    )
}

private fun describe(
    rider: OwnRider?,
    photo: WorkPhoto?,
): String {
    val today = Clock.System.now().toDay()

    return when {
        rider == null -> "app.rider_row_help"
        photo?.isAsked(today) == true -> "app.work_photo_row"
        else -> "app.rider_state.${rider.state}"
    }
}

@Composable
fun JoiningPages(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    part: JoiningPart,
    onClose: () -> Unit,
) {
    val book = parts.joining
    val texts = LocalTexts.current
    val info by book.info.collectAsState()
    var round by remember { mutableStateOf(0) }
    val reading = rememberWork(round)
    val known = info

    LaunchedEffect(round) { reading.run { book.look() } }

    if (known == null) {
        Page(title = texts.write("app.${part.name.lowercase()}"), back = Action(texts.write("app.back"), onClose)) {
            if (reading.problems.isEmpty()) {
                Help(texts.write("app.loading"))
            } else {
                Problem(reading)
                ActionButton(texts.write("app.try_again"), { round++ }, Modifier, ButtonKind.Quiet)
            }
        }
        return
    }

    val shown = Joining(device, parts, book, settings, known, language)

    when (part) {
        JoiningPart.Rider -> RiderPages(shown, onClose)
        JoiningPart.Proof -> ProofPage(shown, onClose)
    }
}

internal class Joining(
    val device: Device,
    val parts: Parts,
    val book: RiderBook,
    val settings: SettingValues,
    val info: JoinInfo,
    val language: String,
    val today: LocalDate = Clock.System.now().toDay(),
)

@Composable
internal fun RiderPages(
    joining: Joining,
    onClose: () -> Unit,
) {
    val answer by joining.book.rider.collectAsState()
    var open by rememberSaveable { mutableStateOf<String?>(null) }
    val close = { open = null }
    val rider = answer.rider
    val kind = joining.info.papers.find { it.key == open }

    when {
        rider == null -> DetailsPage(joining, null, onClose, close)
        open == DETAILS -> DetailsPage(joining, rider, close, close)
        open == VEHICLE -> VehiclesPage(joining, rider, close)
        open == WORK_PHOTO.key -> WorkPhotoPage(joining, close)
        open == LESSON_STEP -> LessonPages(joining, close)
        kind != null -> RiderPaperPage(joining, rider, kind, close)
        else -> StepsPage(joining, rider, onClose) { open = it }
    }
}

internal const val DETAILS = "details"
internal const val VEHICLE = "vehicle"
internal const val LESSON_STEP = "lesson"
