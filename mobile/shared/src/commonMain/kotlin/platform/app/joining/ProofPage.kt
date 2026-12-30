package platform.app.joining

import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import platform.app.looks.parts.Action
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Tone
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts

@Composable
internal fun ProofPage(
    joining: Joining,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    val person by joining.book.person.collectAsState()
    val session by joining.parts.session.state
        .collectAsState()
    val kind = joining.info.paper(joining.info.proof)
    val paper = person.nationalId

    Page(
        title = texts.write("app.proof"),
        help = texts.write("app.proof_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        if (person.isChecked) {
            Notice(texts.write("app.proof_checked"), icon = "check")
            return@Page
        }
        if (paper?.state == PaperState.Waiting) {
            Notice(texts.write("app.paper_waiting"), tone = Tone.Info, icon = "hourglass")
            return@Page
        }
        paper?.refusal?.let { Refused(joining, it) }
        PaperForm(
            joining,
            PaperDraft(kind.key, name = person.name ?: session.account?.name.orEmpty()),
            kind,
            work,
            hasName = true,
        ) { joining.book.prove(kind) }
    }
}
