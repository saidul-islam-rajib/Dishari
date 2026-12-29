package platform.app.location

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import platform.app.looks.Looks
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Notice
import platform.app.looks.parts.SwitchRow
import platform.app.looks.parts.Tone
import platform.app.texts.LocalTexts

@Composable
fun LocationChoice(
    access: LocationAccess,
    isOn: Boolean,
    onChange: (Boolean) -> Unit,
) {
    val texts = LocalTexts.current
    val state by access.state.collectAsState()

    Column(verticalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
        SwitchRow(
            texts.write("app.location"),
            isOn,
            help = if (isOn) null else texts.write("app.location_off"),
            onChange = onChange,
        )

        if (isOn && state != Access.Exact) {
            val problem = if (state == Access.Rough) "app.location_rough" else "app.location_refused"

            Notice(texts.write(problem), tone = Tone.Warn, icon = "circle-alert") {
                if (state == Access.NotAsked) {
                    ActionButton(texts.write("app.location_ask"), access::ask, kind = ButtonKind.Quiet)
                } else {
                    ActionButton(
                        texts.write("app.open_phone_settings"),
                        access::openPhoneSettings,
                        kind = ButtonKind.Quiet,
                    )
                }
            }
        }
    }
}
