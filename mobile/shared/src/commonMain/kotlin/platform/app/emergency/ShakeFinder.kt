package platform.app.emergency

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import platform.app.collecting.Motion
import platform.app.collecting.MotionSource
import platform.app.settings.Preferences
import platform.app.settings.SettingValues
import kotlin.math.exp
import kotlin.math.sqrt
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds

data class ShakeRules(
    val strength: Double,
    val swings: Int,
) {
    companion object {
        fun from(settings: SettingValues) =
            ShakeRules(settings.number("shake.strength"), settings.wholeNumber("shake.swings"))
    }
}

class ShakeFinder(
    private val rules: ShakeRules,
) {
    private var pull: Motion? = null
    private var swing: Motion? = null
    private var count = 0

    fun take(motion: Motion): Boolean {
        val rest = settle(motion)
        val push = Motion(motion.at, motion.x - rest.x, motion.y - rest.y, motion.z - rest.z)
        if (push.size < rules.strength) return false
        val before = swing
        val since = before?.let { push.at - it.at }

        when {
            before == null || since == null || since > LONGEST_SWING || since.isNegative() -> {
                count = 1
                swing = push
            }

            before.isAgainst(push) -> {
                count = if (since < SHORTEST_SWING) 1 else count + 1
                swing = push
            }
        }
        if (count < rules.swings) return false
        count = 0
        swing = null
        return true
    }

    private fun settle(motion: Motion): Motion {
        val before = pull
        val passed = before?.let { (motion.at - it.at) / 1.seconds } ?: 0.0
        val share = 1 - exp(-maxOf(passed, 0.0) / SETTLE_SECONDS)
        val next =
            if (before == null) {
                motion
            } else {
                Motion(
                    motion.at,
                    before.x + (motion.x - before.x) * share,
                    before.y + (motion.y - before.y) * share,
                    before.z + (motion.z - before.z) * share,
                )
            }
        pull = next
        return next
    }

    private val Motion.size: Double get() = sqrt(x * x + y * y + z * z)

    private fun Motion.isAgainst(other: Motion) = x * other.x + y * other.y + z * other.z < OPPOSITE * size * other.size

    private companion object {
        val SHORTEST_SWING = 60.milliseconds
        val LONGEST_SWING = 500.milliseconds
        const val SETTLE_SECONDS = 1.0
        const val OPPOSITE = -0.7
    }
}

class ShakeWatch(
    private val motion: MotionSource,
    private val settings: StateFlow<SettingValues>,
    private val preferences: StateFlow<Preferences>,
) {
    private val shaken = MutableStateFlow<Duration?>(null)

    val found: StateFlow<Duration?> = shaken.asStateFlow()

    val trial = Trial()

    fun clear() {
        shaken.value = null
    }

    suspend fun run(isRiding: Flow<Boolean>) =
        combine(
            isRiding,
            settings,
            preferences.map { it.shakesForHelp },
            trial.isOpen,
        ) { riding, values, wants, tries ->
            if (!riding && values.isOn("shake.is_on") && (wants || tries)) ShakeRules.from(values) else null
        }.distinctUntilChanged().collectLatest { rules ->
            if (rules != null) {
                val finder = ShakeFinder(rules)

                motion.samples().collect { sample ->
                    if (finder.take(sample) && !trial.pass()) shaken.value = sample.at
                }
            }
        }
}
