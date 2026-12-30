package platform.app.emergency

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import platform.app.Parts
import platform.app.looks.Looks
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Countdown
import platform.app.looks.parts.Headline
import platform.app.looks.parts.Page
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.texts.LocalTexts

@Composable
fun CrashPage(
    parts: Parts,
    question: CrashQuestion,
    words: String,
    secondsLeft: Int,
) {
    val texts = LocalTexts.current
    val session by parts.session.state.collectAsState()
    val contacts by parts.contacts.all.collectAsState()
    val names = contacts.filter { it.state == ContactState.Agreed }.joinToString { it.name }
    val next =
        when {
            !session.isSignedIn -> "${words}_opens_help"
            names.isEmpty() -> "${words}_tells_team"
            else -> "${words}_tells"
        }

    Box(Modifier.fillMaxSize().background(Looks.colors.bad).safeDrawingPadding()) {
        Page(
            tone = Tone.Danger,
            foot = {
                ActionButton(
                    texts.write("${words}_okay"),
                    question::answer,
                    Modifier.fillMaxWidth(),
                    ButtonKind.Quiet,
                    "check",
                    isLarge = true,
                )
                ActionButton(
                    texts.write("${words}_help"),
                    question::askForHelp,
                    Modifier.fillMaxWidth(),
                    ButtonKind.BadEdge,
                    EMERGENCY_ICON,
                )
            },
        ) {
            Headline(texts.write("${words}_question"))
            Countdown(secondsLeft)
            Words(texts.write(next, mapOf("names" to names, "seconds" to secondsLeft)))
        }
    }
}
