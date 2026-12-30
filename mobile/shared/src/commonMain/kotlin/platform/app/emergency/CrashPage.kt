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
import platform.app.looks.parts.Headline
import platform.app.looks.parts.Page
import platform.app.looks.parts.Words
import platform.app.texts.LocalTexts

@Composable
fun CrashPage(
    parts: Parts,
    secondsLeft: Int,
) {
    val texts = LocalTexts.current
    val session by parts.session.state.collectAsState()
    val contacts by parts.contacts.all.collectAsState()
    val names = contacts.filter { it.state == ContactState.Agreed }.joinToString { it.name }
    val next =
        when {
            !session.isSignedIn -> "app.crash_opens_help"
            names.isEmpty() -> "app.crash_tells_team"
            else -> "app.crash_tells"
        }

    Box(Modifier.fillMaxSize().background(Looks.colors.page).safeDrawingPadding()) {
        Page(
            foot = {
                ActionButton(
                    texts.write("app.crash_okay"),
                    parts.crash::answer,
                    Modifier.fillMaxWidth(),
                    icon = "check",
                    isLarge = true,
                )
                ActionButton(
                    texts.write("app.crash_help"),
                    parts.crash::askForHelp,
                    Modifier.fillMaxWidth(),
                    ButtonKind.Bad,
                    EMERGENCY_ICON,
                )
            },
        ) {
            Headline(texts.write("app.crash_question"))
            Words(texts.write(next, mapOf("names" to names, "seconds" to secondsLeft)))
        }
    }
}
