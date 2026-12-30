package platform.app.signals

import kotlin.math.PI
import kotlin.math.min
import kotlin.math.sin

private const val HEADER_SIZE = 44
private const val SAMPLE_SIZE = 2
private const val FORMAT_SIZE = 16
private const val PLAIN = 1
private const val BYTE = 8

open class Tune(
    seconds: Double,
    draw: (second: Double) -> Double,
) {
    val samples: ShortArray by lazy {
        ShortArray((RATE * seconds).toInt()) { (draw(it.toDouble() / RATE) * Short.MAX_VALUE).toInt().toShort() }
    }

    val bytes: ByteArray by lazy {
        ByteArray(
            samples.size * SAMPLE_SIZE,
        ) { (samples[it / SAMPLE_SIZE].toInt() shr (it % SAMPLE_SIZE * BYTE)).toByte() }
    }

    val wave: ByteArray by lazy {
        val size = bytes.size
        val header =
            "RIFF".encodeToByteArray() + bytesOf(HEADER_SIZE - BYTE + size, Int.SIZE_BYTES) +
                "WAVEfmt ".encodeToByteArray() +
                bytesOf(FORMAT_SIZE, Int.SIZE_BYTES) + bytesOf(PLAIN, SAMPLE_SIZE) + bytesOf(1, SAMPLE_SIZE) +
                bytesOf(RATE, Int.SIZE_BYTES) + bytesOf(RATE * SAMPLE_SIZE, Int.SIZE_BYTES) +
                bytesOf(SAMPLE_SIZE, SAMPLE_SIZE) +
                bytesOf(FORMAT_SIZE, SAMPLE_SIZE) + "data".encodeToByteArray() + bytesOf(size, Int.SIZE_BYTES)
        header + bytes
    }

    private fun bytesOf(
        value: Int,
        count: Int,
    ) = ByteArray(count) { (value shr (it * BYTE)).toByte() }

    companion object {
        const val RATE = 44_100
    }
}

private const val BEEP_SECONDS = 0.25
private const val BEEP_LOUDNESS = 0.9
private const val FADE = 0.01
private val tones = listOf(1_400.0, 1_800.0)

object Beep : Tune(BEEP_SECONDS, { second ->
    val tone = tones[(second / BEEP_SECONDS * tones.size).toInt()]
    val fade = min(1.0, min(second, BEEP_SECONDS - second) / FADE)
    sin(2 * PI * tone * second) * fade * BEEP_LOUDNESS
})

private const val SWEEP_SECONDS = 1.0
private const val MIDDLE_TONE = 1_100.0
private const val TONE_SWING = 400.0

object SirenTune : Tune(SWEEP_SECONDS, { second ->
    sin(2 * PI * MIDDLE_TONE * second - TONE_SWING * sin(2 * PI * second))
})
