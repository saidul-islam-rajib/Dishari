package platform.app.signals

import android.content.Context
import android.media.AudioAttributes
import android.os.Build
import android.os.VibrationAttributes
import android.os.VibrationEffect
import android.os.Vibrator
import kotlin.time.Duration

class AndroidVibration(
    context: Context,
) : Vibration {
    private val motor = context.getSystemService(Vibrator::class.java)

    override val isPossible: Boolean get() = motor.hasVibrator()

    override fun vibrate(onAndOff: List<Duration>) {
        val times = longArrayOf(0) + onAndOff.map { it.inWholeMilliseconds }
        val strengths = IntArray(times.size) { if (it % 2 == 0) 0 else STRONGEST }
        val effect = VibrationEffect.createWaveform(times, strengths, NO_REPEAT)

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            motor.vibrate(effect, VibrationAttributes.createForUsage(VibrationAttributes.USAGE_ALARM))
        } else {
            @Suppress("DEPRECATION")
            motor.vibrate(effect, AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_ALARM).build())
        }
    }

    private companion object {
        const val STRONGEST = 255
        const val NO_REPEAT = -1
    }
}
