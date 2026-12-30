package platform.app.joining

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.ContentScale
import kotlinx.coroutines.launch
import org.jetbrains.compose.resources.decodeToImageBitmap
import platform.app.account.Problem
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.DayEntry
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Tone
import platform.app.looks.parts.rounded
import platform.app.reporting.ShotKind
import platform.app.reporting.ShotProblem
import platform.app.reporting.ShotResult
import platform.app.reporting.takeShot
import platform.app.shared.Work
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import platform.app.texts.day

private const val LONGEST_NUMBER = 60
private const val PAPER_CAMERA = "app.paper_camera"
private const val PICTURE_PIXELS = "papers.picture_pixels"

@Composable
internal fun RiderPaperPage(
    joining: Joining,
    rider: OwnRider,
    kind: PaperKind,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    val step = rider.steps.find { it.paper == kind.key }
    val vehicleId = rider.vehicleOf(kind)
    val isWaiting = step?.state == StepState.Waiting || step?.hasNewer == true

    Page(
        title = kind.nameIn(joining.language),
        help = kind.helpIn(joining.language),
        back = Action(texts.write("app.back"), onClose),
    ) {
        rider.refusalOf(kind)?.takeIf { !isWaiting }?.let { Refused(joining, it) }
        when {
            isWaiting -> Notice(texts.write("app.paper_waiting"), tone = Tone.Info, icon = "hourglass")
            step?.state == StepState.Ended -> Notice(texts.write("app.paper_ended"), tone = Tone.Bad)
            step?.state == StepState.Given -> Notice(texts.write("app.paper_given"), icon = "check")
            step?.state == StepState.Accepted -> Notice(texts.write("app.paper_accepted"), icon = "check")
        }
        step?.lastDay?.let { Help(texts.write("app.paper_step_until", mapOf("day" to texts.day(it)))) }
        if (isWaiting && rider.state == RiderState.Waiting) return@Page
        PaperForm(joining, PaperDraft(kind.key, vehicleId), kind, work) {
            joining.book.givePaper(kind, vehicleId)
            onClose()
        }
    }
}

@Composable
internal fun Refused(
    joining: Joining,
    refusal: PaperRefusal,
) = Notice(
    LocalTexts.current.write(
        "app.paper_refused",
        mapOf("reason" to joining.info.explain(refusal, joining.language)),
    ),
    tone = Tone.Bad,
    icon = "triangle-alert",
)

@Composable
internal fun ColumnScope.PaperForm(
    joining: Joining,
    start: PaperDraft,
    kind: PaperKind,
    work: Work,
    hasName: Boolean = false,
    onSend: suspend () -> Unit,
) {
    val texts = LocalTexts.current
    val box = joining.book.box
    val drafts by box.drafts.collectAsState()
    val draft = drafts.find { it.isFor(start.kind, start.vehicleId) } ?: start

    PaperPictures(joining, draft, kind, work)
    if (hasName) {
        Entry(
            texts.write("app.rider_name"),
            draft.name,
            help = texts.write("app.rider_name_help"),
            enabled = !work.isBusy,
        ) { typed -> box.change(draft) { it.copy(name = typed.take(LONGEST_NUMBER)) } }
    }
    if (kind.number != null) {
        Entry(texts.write("app.paper_number"), draft.number, enabled = !work.isBusy) { typed ->
            box.change(draft) { it.copy(number = typed.take(LONGEST_NUMBER)) }
        }
    }
    if (kind.hasLastDay) {
        Group(texts.write("app.paper_last_day")) {
            DayEntry(draft.lastDay) { day -> box.change(draft) { it.copy(lastDay = day) } }
        }
    }
    Problem(work)
    ActionButton(
        texts.write(if (work.isBusy) "app.paper_sending" else "app.paper_send"),
        { work.start(onSend) },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy && draft.isFull(kind) && (!hasName || draft.name.isNotBlank()),
    )
    Help(texts.write("app.rider_private"))
}

@Composable
internal fun PaperPictures(
    joining: Joining,
    draft: PaperDraft,
    kind: PaperKind,
    work: Work,
) {
    val texts = LocalTexts.current
    val scope = rememberCoroutineScope()
    val device = joining.device
    val box = joining.book.box
    var result by remember { mutableStateOf<ShotResult?>(null) }
    var isBusy by remember { mutableStateOf(false) }

    fun take(side: String) {
        scope.launch {
            isBusy = true

            try {
                val shot = device.takeShot(ShotKind.Picture, joining.settings, device.papers)
                result = shot.result

                if (shot.result == ShotResult.Taken) {
                    device.camera.shrink(device.papers.find(shot.name), joining.settings.wholeNumber(PICTURE_PIXELS))
                    box.change(draft) { it.withPicture(side, TakenPicture(shot.name)) }
                }
            } finally {
                isBusy = false
            }
        }
    }

    if (ShotKind.Picture !in device.camera.kinds) Notice(texts.write("${PAPER_CAMERA}_not_possible"), tone = Tone.Warn)

    kind.pictures.forEach { side ->
        val picture = draft.pictures[side]
        val name = texts.write("app.paper_side.$side")

        Panel {
            if (kind.pictures.size > 1) Strong(name)
            picture?.let { Preview(box, it, name) }
            ActionButton(
                nameShot(texts, picture == null, name.takeIf { kind.pictures.size > 1 }),
                { take(side) },
                Modifier.fillMaxWidth(),
                if (picture == null) ButtonKind.Soft else ButtonKind.Quiet,
                "camera",
                !isBusy && !work.isBusy && ShotKind.Picture in device.camera.kinds,
            )
        }
    }
    ShotProblem(device, result, PAPER_CAMERA)
}

private fun nameShot(
    texts: Texts,
    isFirst: Boolean,
    side: String?,
): String {
    val key = if (isFirst) "app.paper_take" else "app.paper_take_again"
    return side?.let { texts.write("${key}_side", mapOf("side" to it)) } ?: texts.write(key)
}

@Composable
private fun Preview(
    box: PaperBox,
    picture: TakenPicture,
    name: String,
) {
    val shown = remember(picture.name) { runCatching { box.read(picture).decodeToImageBitmap() }.getOrNull() }

    if (shown == null) {
        Help(LocalTexts.current.write("app.paper_taken"))
    } else {
        Image(shown, name, Modifier.fillMaxWidth().rounded(), contentScale = ContentScale.FillWidth)
    }
}
