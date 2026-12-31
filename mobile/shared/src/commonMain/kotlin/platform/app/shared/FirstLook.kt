package platform.app.shared

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalUriHandler
import kotlinx.coroutines.delay
import kotlinx.serialization.Serializable
import platform.app.connection.Network
import platform.app.connection.NetworkWatch
import platform.app.connection.ServerRefusal
import platform.app.connection.SteadyNetwork
import platform.app.files.AppFiles
import platform.app.files.tolerantJson
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Bones
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.EmptyPlace
import platform.app.looks.parts.Help
import platform.app.looks.parts.Stand
import platform.app.support.tryOpen
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import kotlin.time.Duration.Companion.seconds

@Serializable
data class WaitingTimes(
    val shapesAfterSeconds: Double = 0.0,
    val slowSeconds: Double = Double.MAX_VALUE,
)

suspend fun AppFiles.readWaitingTimes(): WaitingTimes = tolerantJson.decodeFromString(read("waiting.json"))

class PageHelp(
    val times: WaitingTimes = WaitingTimes(),
    val network: NetworkWatch = SteadyNetwork,
    val pauseEnds: String = "",
    val store: String = "",
)

val LocalPageHelp = staticCompositionLocalOf { PageHelp() }

internal enum class Fault(
    val icon: String,
) {
    Offline("wifi-off"),
    Paused("wrench"),
    TooOld("download"),
    SignedOut("log-out"),
    Closed("lock"),
    Gone("file-question-mark"),
    Ours("cloud-off"),
    ;

    val title get() = "app.fault.${name.lowercase()}"
    val help get() = "app.fault.${name.lowercase()}_help"

    companion object {
        private const val NOT_ALLOWED = 403
        private const val NOT_FOUND = 404
        private const val SERVER_FAULT = 500

        fun find(refusal: ServerRefusal): Fault? =
            when {
                refusal.isOffline -> Offline
                refusal.has(ServerRefusal.PAUSED) -> Paused
                refusal.has(ServerRefusal.TOO_OLD) -> TooOld
                refusal.isSignedOut -> SignedOut
                refusal.status == NOT_ALLOWED -> Closed
                refusal.status == NOT_FOUND -> Gone
                refusal.status >= SERVER_FAULT -> Ours
                else -> null
            }
    }
}

internal fun Texts.explainPause(ends: String): String =
    if (ends.isBlank()) write("app.fault.paused_help") else write("app.fault.paused_until", mapOf("time" to ends))

@Composable
fun FirstLook(
    work: Work,
    onAgain: () -> Unit,
) = work.refusal?.let { Failed(it, onAgain) } ?: Loading()

@Composable
fun ListLook(
    work: Work,
    isEmpty: Boolean,
    none: String,
    onAgain: () -> Unit,
) {
    when {
        !isEmpty -> work.refusal?.let { AgainRow(it, onAgain) }
        work.hasWorked -> EmptyPlace(none)
        else -> FirstLook(work, onAgain)
    }
}

@Composable
private fun Loading() {
    val texts = LocalTexts.current
    val times = LocalPageHelp.current.times
    val hasShapes by produceState(false, times) {
        delay(times.shapesAfterSeconds.seconds)
        value = true
    }
    val isSlow by produceState(false, times) {
        delay(times.slowSeconds.seconds)
        value = true
    }

    Help(texts.write(if (isSlow) "app.slow" else "app.loading"))
    if (hasShapes) Bones()
}

@Composable
private fun Failed(
    refusal: ServerRefusal,
    onAgain: () -> Unit,
) {
    val texts = LocalTexts.current
    val links = LocalUriHandler.current
    val page = LocalPageHelp.current
    val fault = Fault.find(refusal)
    val own = refusal.problems.filterNot { it.code.startsWith(GENERAL) || it.code == NO_INTERNET }

    AgainWhenOnline(refusal, onAgain)
    Stand(
        (fault ?: Fault.Ours).icon,
        texts.write((fault ?: Fault.Ours).title),
        when {
            fault == Fault.Paused -> {
                texts.explainPause(page.pauseEnds)
            }

            own.isNotEmpty() || fault == null -> {
                own.ifEmpty { refusal.problems }.joinToString(
                    "\n",
                ) { it.explain(texts) }
            }

            else -> {
                texts.write(fault.help)
            }
        },
    ) {
        if (fault == Fault.TooOld && page.store.isNotBlank()) {
            ActionButton(texts.write("app.update"), { links.tryOpen(page.store) }, icon = "download")
        }
        TryAgain(onAgain)
    }
}

@Composable
private fun AgainRow(
    refusal: ServerRefusal,
    onAgain: () -> Unit,
) {
    val texts = LocalTexts.current

    AgainWhenOnline(refusal, onAgain)
    refusal.problems.forEach { EmptyPlace(it.explain(texts), icon = (Fault.find(refusal) ?: Fault.Ours).icon) }
    TryAgain(onAgain)
}

@Composable
private fun TryAgain(onAgain: () -> Unit) =
    ActionButton(
        LocalTexts.current.write("app.try_again"),
        onAgain,
        Modifier.fillMaxWidth(),
        ButtonKind.Quiet,
        icon = "refresh-cw",
    )

@Composable
private fun AgainWhenOnline(
    refusal: ServerRefusal,
    onAgain: () -> Unit,
) {
    val network by LocalPageHelp.current.network.state
        .collectAsState()
    val again by rememberUpdatedState(onAgain)
    var wasGone by remember(refusal) { mutableStateOf(false) }

    LaunchedEffect(network, refusal) {
        when {
            !refusal.isOffline -> Unit
            network == Network.None -> wasGone = true
            wasGone -> again()
        }
    }
}

private const val GENERAL = "request."
private const val NO_INTERNET = "app.no_connection"
