package platform.app.signals

import kotlin.math.PI
import kotlin.math.min
import kotlin.math.sin

object Beep {
    const val RATE = 44_100
    private const val SECONDS = 0.25
    private const val LOUDNESS = 0.9
    private const val FADE = 0.01
    private const val HEADER_SIZE = 44
    private const val SAMPLE_SIZE = 2
    private const val FORMAT_SIZE = 16
    private const val PLAIN = 1
    private const val BYTE = 8
    private val tones = listOf(1_400.0, 1_800.0)

    val samples: ShortArray by lazy {
        val count = (RATE * SECONDS).toInt()
        ShortArray(count) { at ->
            val second = at.toDouble() / RATE
            val tone = tones[at * tones.size / count]
            val fade = min(1.0, min(second, SECONDS - second) / FADE)
            (sin(2 * PI * tone * second) * fade * LOUDNESS * Short.MAX_VALUE).toInt().toShort()
        }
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
}
