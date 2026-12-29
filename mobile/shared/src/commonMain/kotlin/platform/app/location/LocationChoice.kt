package platform.app.location

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import platform.app.texts.LocalTexts

@Composable
fun LocationChoice(
    access: LocationAccess,
    isOn: Boolean,
    onChange: (Boolean) -> Unit,
) {
    val texts = LocalTexts.current
    val state by access.state.collectAsState()

    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Row(
            Modifier
                .fillMaxWidth()
                .heightIn(min = 48.dp)
                .toggleable(isOn, role = Role.Switch, onValueChange = onChange),
            horizontalArrangement = Arrangement.spacedBy(12.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Text(texts.write("app.location"), Modifier.weight(1f), style = MaterialTheme.typography.titleMedium)
            Switch(isOn, onCheckedChange = null)
        }

        if (!isOn) {
            Text(texts.write("app.location_off"))
        } else if (state != Access.Exact) {
            Text(texts.write(if (state == Access.Rough) "app.location_rough" else "app.location_refused"))

            if (state == Access.NotAsked) {
                OutlinedButton(access::ask) { Text(texts.write("app.location_ask")) }
            } else {
                OutlinedButton(access::openPhoneSettings) { Text(texts.write("app.open_phone_settings")) }
            }
        }
    }
}
