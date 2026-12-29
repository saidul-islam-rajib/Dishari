package platform.app.shared

import kotlin.time.Duration
import kotlin.time.Duration.Companion.minutes

private val LONGEST_WAIT = 15.minutes

class Waits(
    private var wait: Duration,
) {
    fun next(): Duration = wait.also { wait = (it * 2).coerceAtMost(LONGEST_WAIT) }
}
