package platform.app.joining

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import platform.app.account.Problem
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Entry
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.SwitchRow
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.day

private const val LONGEST_NOTE = 300
private const val HELMET = "hard-hat"
private const val FACE = "scan-face"

@Composable
internal fun WorkPhotoNews(
    joining: Joining,
    onOpen: () -> Unit,
) {
    val texts = LocalTexts.current
    val answer by joining.book.work.collectAsState()
    val photo = answer.photo ?: return
    val last = mapOf("day" to texts.day(photo.goodUntil))
    val isAsked = photo.isAsked(joining.today)
    val isClosed = photo.isClosed(joining.today)
    val help =
        when {
            isClosed && !isAsked -> texts.write("app.work_photo_closed_waiting")
            isClosed -> texts.write("app.work_photo_closed")
            isAsked -> texts.write("app.work_photo_asked", last)
            photo.state == WorkPhotoState.Waiting -> texts.write("app.work_photo_waiting", last)
            else -> texts.write("app.work_photo_later", mapOf("day" to texts.day(photo.sendFrom)))
        }

    ListRow(
        texts.write("app.work_photo"),
        help = help,
        lead = {
            IconBox(
                if (photo.needsHelmet) HELMET else FACE,
                tone =
                    when {
                        isClosed -> Tone.Bad
                        isAsked -> Tone.Warn
                        else -> Tone.Sunk
                    },
            )
        },
        onClick = onOpen,
    )
}

@Composable
internal fun WorkPhotoPage(
    joining: Joining,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val answer by joining.book.work.collectAsState()
    val isMoving by joining.parts.safety.isMoving
        .collectAsState()
    val photo = answer.photo

    Page(
        title = texts.write("app.work_photo"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        when {
            photo == null -> {
                Help(texts.write("app.work_photo_not_needed"))
            }

            photo.state == WorkPhotoState.Waiting -> {
                Panel(tone = Tone.Info) {
                    GroupTitle(texts.write("app.work_photo_sent"))
                    Words(texts.write("app.work_photo_sent_help"))
                }
            }

            !photo.isAsked(joining.today) -> {
                Notice(
                    texts.write("app.work_photo_later", mapOf("day" to texts.day(photo.sendFrom))),
                    tone = Tone.Good,
                    icon = "circle-check",
                )
            }

            isMoving -> {
                Notice(texts.write("app.work_photo_moving"), tone = Tone.Warn, icon = "octagon-alert")
            }

            else -> {
                SendWorkPhoto(joining, photo)
            }
        }
    }
}

@Composable
private fun SendWorkPhoto(
    joining: Joining,
    photo: WorkPhoto,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    val box = joining.book.box
    val drafts by box.drafts.collectAsState()
    val draft = drafts.find { it.isFor(WORK_PHOTO.key, null) } ?: PaperDraft(WORK_PHOTO.key)
    val isRefused = photo.state == WorkPhotoState.Refused
    var agrees by rememberSaveable { mutableStateOf(false) }
    var note by rememberSaveable { mutableStateOf("") }

    if (isRefused) {
        Notice(
            texts.write(
                "app.paper_refused",
                mapOf("reason" to joining.info.explain(photo, joining.language)),
            ),
            tone = Tone.Bad,
            icon = "triangle-alert",
        )
    }
    Words(texts.write(if (photo.needsHelmet) "app.work_photo_helmet" else "app.work_photo_face"))
    PaperPictures(joining, draft, WORK_PHOTO, work)
    if (isRefused) {
        Entry(
            texts.write("app.work_photo_note"),
            note,
            help = texts.write("app.work_photo_note_help"),
            enabled = !work.isBusy,
        ) { note = it.take(LONGEST_NOTE) }
    }
    if (!photo.hasAgreed) {
        SwitchRow(
            texts.write("app.work_photo_agree"),
            agrees,
            !work.isBusy,
            texts.write("app.work_photo_agree_help"),
        ) { agrees = it }
    }
    Problem(work)
    ActionButton(
        texts.write(if (work.isBusy) "app.paper_sending" else "app.work_photo_send"),
        { work.start { joining.book.sendWorkPhoto(agrees, note) } },
        Modifier.fillMaxWidth(),
        enabled = !work.isBusy && draft.isFull(WORK_PHOTO) && (photo.hasAgreed || agrees),
    )
    Help(texts.write("app.work_photo_private"))
}
