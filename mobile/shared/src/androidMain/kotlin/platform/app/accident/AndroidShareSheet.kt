package platform.app.accident

import android.content.ActivityNotFoundException
import android.content.ClipData
import android.content.Context
import android.content.Intent
import android.net.Uri
import androidx.core.content.FileProvider
import kotlinx.io.files.Path
import java.io.File

private const val ONLY_TEXT = "text/plain"

class AndroidShareSheet(
    private val context: Context,
) : ShareSheet {
    override suspend fun open(
        title: String,
        text: String,
        files: List<Path>,
        type: String,
    ): Boolean {
        val places =
            files.map { FileProvider.getUriForFile(context, "${context.packageName}.files", File(it.toString())) }

        return try {
            context.startActivity(
                Intent
                    .createChooser(
                        describe(title, text, places, type),
                        title,
                    ).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
            )
            true
        } catch (_: ActivityNotFoundException) {
            false
        }
    }

    private fun describe(
        title: String,
        text: String,
        places: List<Uri>,
        type: String,
    ): Intent {
        val intent = Intent(if (places.isEmpty()) Intent.ACTION_SEND else Intent.ACTION_SEND_MULTIPLE)
        intent.type = if (places.isEmpty()) ONLY_TEXT else type
        intent.putExtra(Intent.EXTRA_SUBJECT, title)
        intent.putExtra(Intent.EXTRA_TEXT, text)

        if (places.isNotEmpty()) {
            intent.putParcelableArrayListExtra(Intent.EXTRA_STREAM, ArrayList(places))
            intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
            intent.clipData =
                ClipData(title, arrayOf(type), ClipData.Item(places.first())).also { clip ->
                    places.drop(1).forEach { clip.addItem(ClipData.Item(it)) }
                }
        }
        return intent
    }
}
