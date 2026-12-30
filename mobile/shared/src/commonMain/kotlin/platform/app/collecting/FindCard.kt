package platform.app.collecting

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.layout.ContentScale
import kotlinx.coroutines.launch
import org.jetbrains.compose.resources.decodeToImageBitmap
import platform.app.Parts
import platform.app.connection.ServerRefusal
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Help
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Wrong
import platform.app.looks.parts.rounded
import platform.app.texts.LocalTexts

private sealed interface Shown {
    data object Loading : Shown

    data object Missing : Shown

    class Ready(
        val picture: ImageBitmap,
    ) : Shown
}

@Composable
fun FindCard(
    parts: Parts,
    language: String,
) {
    val open by parts.finds.open.collectAsState(emptyList())
    LaunchedEffect(Unit) { parts.finds.look() }
    open.firstOrNull()?.let { FindQuestion(parts, it, open.size - 1, language) }
}

@Composable
private fun FindQuestion(
    parts: Parts,
    find: OwnFind,
    others: Int,
    language: String,
) {
    val texts = LocalTexts.current
    val scope = rememberCoroutineScope()
    val map by parts.holeMap.copy.collectAsState()
    var isBusy by remember(find.id) { mutableStateOf(false) }
    var problem by remember(find.id) { mutableStateOf<ServerRefusal?>(null) }
    val name = parts.guide.nameOf(find.type, map, language)
    val shown by produceState<Shown>(Shown.Loading, find.id) {
        value = Shown.Loading
        value = parts.finds
            .readPicture(find)
            ?.let(::decode)
            ?.let(Shown::Ready) ?: Shown.Missing
    }

    fun answer(answer: FindAnswer) {
        isBusy = true
        scope.launch {
            try {
                parts.finds.answer(find, answer)
            } catch (refusal: ServerRefusal) {
                problem = refusal
            } finally {
                isBusy = false
            }
        }
    }

    Panel {
        GroupTitle(texts.write("app.find_question", mapOf("name" to name)))
        when (val picture = shown) {
            Shown.Loading -> {
                Help(texts.write("app.find_loading"))
            }

            Shown.Missing -> {
                Help(texts.write("app.find_no_picture"))
            }

            is Shown.Ready -> {
                Image(
                    picture.picture,
                    texts.write("app.find_picture"),
                    Modifier.fillMaxWidth().rounded(),
                    contentScale = ContentScale.FillWidth,
                )
                FindAnswer.entries.forEach { choice ->
                    ActionButton(
                        texts.write("app.find_answer.${choice.name}"),
                        { answer(choice) },
                        Modifier.fillMaxWidth(),
                        if (choice == FindAnswer.Yes) ButtonKind.Main else ButtonKind.Quiet,
                        enabled = !isBusy,
                    )
                }
            }
        }
        problem?.problems?.forEach { Wrong(it.explain(texts)) }
        Help(texts.write("app.find_help"))
        if (others > 0) Help(texts.write("app.find_others", mapOf("count" to others)))
    }
}

private fun decode(bytes: ByteArray): ImageBitmap? = runCatching { bytes.decodeToImageBitmap() }.getOrNull()
