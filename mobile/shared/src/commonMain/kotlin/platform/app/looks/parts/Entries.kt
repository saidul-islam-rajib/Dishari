package platform.app.looks.parts

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.semantics.contentType
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import platform.app.looks.Looks

@Composable
fun Entry(
    label: String,
    value: String,
    modifier: Modifier = Modifier,
    keyboard: KeyboardType = KeyboardType.Text,
    content: ContentType? = null,
    help: String? = null,
    enabled: Boolean = true,
    isLong: Boolean = false,
    onDone: () -> Unit = {},
    onChange: (String) -> Unit,
) = OutlinedTextField(
    value,
    onChange,
    modifier.fillMaxWidth().semantics { content?.let { contentType = it } },
    enabled = enabled,
    textStyle = Looks.letters.large,
    label = { Text(label) },
    supportingText = help?.let { { Text(it) } },
    keyboardOptions =
        KeyboardOptions(keyboardType = keyboard, imeAction = if (isLong) ImeAction.Default else ImeAction.Done),
    keyboardActions = KeyboardActions(onDone = { onDone() }),
    singleLine = !isLong,
    shape = MaterialTheme.shapes.medium,
    colors =
        OutlinedTextFieldDefaults.colors(
            focusedContainerColor = Looks.colors.card,
            unfocusedContainerColor = Looks.colors.card,
            focusedBorderColor = Looks.colors.main,
            unfocusedBorderColor = Looks.colors.soft,
        ),
)
