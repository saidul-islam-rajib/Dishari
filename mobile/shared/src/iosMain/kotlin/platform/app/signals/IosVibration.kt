package platform.app.signals

import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import platform.AudioToolbox.AudioServicesPlaySystemSound
import platform.AudioToolbox.kSystemSoundID_Vibrate
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds

@OptIn(ExperimentalForeignApi::class)
class IosVibration(
    private val scope: CoroutineScope,
    private val buzz: () -> Unit = { AudioServicesPlaySystemSound(kSystemSoundID_Vibrate) },
) : Vibration {
    private var running: Job? = null

    override val isPossible = true

    override fun vibrate(onAndOff: List<Duration>) {
        running?.cancel()
        running =
            scope.launch {
                onAndOff.chunked(2).forEach { part ->
                    buzz()
                    delay(BUZZ + (part.getOrNull(1) ?: Duration.ZERO))
                }
            }
    }

    private companion object {
        val BUZZ = 500.milliseconds
    }
}
