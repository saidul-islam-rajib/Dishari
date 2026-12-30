package platform.app.emergency

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import platform.app.collecting.MotionSource
import platform.app.riding.Fix
import platform.app.settings.SettingValues
import kotlin.time.Duration

class CrashWatch(
    private val motion: MotionSource,
    private val settings: StateFlow<SettingValues>,
) {
    private val suspected = MutableStateFlow<Duration?>(null)
    private var finder: CrashFinder? = null

    val crash: StateFlow<Duration?> = suspected.asStateFlow()

    fun clear() {
        suspected.value = null
    }

    fun take(fix: Fix) {
        finder?.take(fix)?.let(::note)
    }

    suspend fun run(isRiding: Flow<Boolean>) =
        combine(isRiding, settings) { isRiding, values ->
            if (isRiding && values.isOn("crash.is_watched")) CrashRules.from(values) else null
        }.distinctUntilChanged().collectLatest { rules ->
            finder = rules?.let(::CrashFinder)

            if (rules != null) {
                try {
                    motion.samples().collect { sample -> finder?.take(sample)?.let(::note) }
                } finally {
                    finder = null
                }
            }
        }

    private fun note(at: Duration) {
        suspected.value = at
    }
}
