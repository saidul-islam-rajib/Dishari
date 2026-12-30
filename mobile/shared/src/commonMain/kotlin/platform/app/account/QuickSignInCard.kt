package platform.app.account

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Help
import platform.app.looks.parts.Panel
import platform.app.looks.parts.SwitchRow
import platform.app.settings.SettingValues
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts

private const val QUICK_SIGN_IN = "quick_keys.is_on"

@Composable
fun QuickSignInCard(
    quick: QuickSignIn,
    settings: SettingValues,
    name: String?,
) {
    val texts = LocalTexts.current
    val owner by quick.owner.collectAsState()
    val work = rememberWork()
    val isOn = owner != null

    if (!isOn && (!settings.isOn(QUICK_SIGN_IN) || quick.lockState == LockState.NotPossible)) return
    val hasLock = quick.lockState == LockState.Ready

    Panel {
        SwitchRow(
            texts.write("app.quick_sign_in"),
            isOn,
            canChange = !work.isBusy && (isOn || (hasLock && name != null)),
            help = texts.write(if (hasLock) "app.quick_sign_in_help" else "app.quick_sign_in_no_lock"),
        ) { wanted ->
            work.start { if (wanted) quick.turnOn(name.orEmpty()) else quick.turnOff() }
        }
        Problem(work)
    }
}

@Composable
fun QuickSignInButton(
    quick: QuickSignIn,
    settings: SettingValues,
    isConnected: Boolean,
) {
    val texts = LocalTexts.current
    val owner by quick.owner.collectAsState()
    val work = rememberWork()

    owner?.takeIf { settings.isOn(QUICK_SIGN_IN) && quick.lockState == LockState.Ready }?.let {
        val label = texts.write("app.quick_open", mapOf("name" to it.name))

        ActionButton(
            label,
            { work.start { quick.signIn(label) } },
            Modifier.fillMaxWidth(),
            icon = "fingerprint",
            enabled = isConnected && !work.isBusy,
        )
        Help(texts.write("app.quick_open_help"))
    }
    Problem(work)
}
