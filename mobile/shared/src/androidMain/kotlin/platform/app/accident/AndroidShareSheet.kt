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
private const val PICTURES = "image/*"

class AndroidShareSheet(
    private val context: Context,
) : ShareSheet {
    override suspend fun open(
        title: String,
        text: String,
        pictures: List<Path>,
    ): Boolean {
        val places =
            pictures.map { FileProvider.getUriForFile(context, "${context.packageName}.files", File(it.toString())) }

        return try {
            context.startActivity(
                Intent.createChooser(describe(title, text, places), title).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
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
    ): Intent {
        val intent = Intent(if (places.isEmpty()) Intent.ACTION_SEND else Intent.ACTION_SEND_MULTIPLE)
        intent.type = if (places.isEmpty()) ONLY_TEXT else PICTURES
        intent.putExtra(Intent.EXTRA_SUBJECT, title)
        intent.putExtra(Intent.EXTRA_TEXT, text)

        if (places.isNotEmpty()) {
            intent.putParcelableArrayListExtra(Intent.EXTRA_STREAM, ArrayList(places))
            intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
            intent.clipData =
                ClipData(title, arrayOf(PICTURES), ClipData.Item(places.first())).also { clip ->
                    places.drop(1).forEach { clip.addItem(ClipData.Item(it)) }
                }
        }
        return intent
    }
}
