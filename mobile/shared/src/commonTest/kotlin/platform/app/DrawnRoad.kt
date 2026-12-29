package platform.app

import platform.app.collecting.Motion
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin
import kotlin.random.Random
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

class DrawnRoad(
    private val from: Duration = 100.seconds,
    private val roughness: Double = 0.4,
    private val tilt: Double = 0.6,
    seed: Int = 7,
) {
    private class Push(
        val time: ClosedRange<Duration>,
        val find: (share: Double) -> Double,
    )

    private val random = Random(seed)
    private val ups = mutableListOf<Push>()
    private val fronts = mutableListOf<Push>()
    private val falls = mutableListOf<ClosedRange<Duration>>()
    private var turnedAfter: Duration? = null

    fun shake(
        time: ClosedRange<Duration>,
        strength: Double,
    ) = apply { ups += Push(time) { strength * sin(PI * it) } }

    fun hole(
        at: Duration,
        strength: Double = 12.0,
    ) = shake(at..at + 90.milliseconds, -strength * 0.7).shake(at + 90.milliseconds..at + 170.milliseconds, strength)

    fun breaker(
        at: Duration,
        strength: Double = 9.0,
    ) = shake(at..at + 200.milliseconds, strength).shake(at + 200.milliseconds..at + 400.milliseconds, -strength * 0.7)

    fun brake(
        time: ClosedRange<Duration>,
        strength: Double,
    ) = apply { fronts += Push(time) { strength } }

    fun engine(strength: Double) = shakeAlways(strength)

    fun drop(at: Duration) =
        apply {
            falls += at..at + 400.milliseconds
            shake(at + 400.milliseconds..at + 450.milliseconds, 60.0)
            turnedAfter = at + 450.milliseconds
        }

    private var hum = 0.0

    private fun shakeAlways(strength: Double) = apply { hum = strength }

    fun samples(until: Duration): List<Motion> =
        (0..(until / EVERY).toInt()).map { index ->
            val at = EVERY * index
            val up =
                if (falls.any { at in it }) {
                    0.0
                } else {
                    GRAVITY + ups.sumAt(at) + noise() +
                        hum * sin(2 * PI * 25 * at.inSeconds())
                }
            val front = fronts.sumAt(at) + noise()
            val lean = if (turnedAfter?.let { at > it } == true) tilt + PI / 2 else tilt
            Motion(from + at, noise(), up * cos(lean) - front * sin(lean), up * sin(lean) + front * cos(lean))
        }

    private fun noise() = (random.nextDouble() * 2 - 1) * roughness

    private fun List<Push>.sumAt(at: Duration) =
        filter { at in it.time }.sumOf { it.find((at - it.time.start) / (it.time.endInclusive - it.time.start)) }

    private fun Duration.inSeconds() = this / 1.seconds

    private companion object {
        const val GRAVITY = 9.80665
        val EVERY = 10.milliseconds
    }
}
