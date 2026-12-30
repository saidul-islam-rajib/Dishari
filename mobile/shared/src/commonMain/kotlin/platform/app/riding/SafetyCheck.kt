package platform.app.riding

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.serialization.builtins.serializer
import platform.app.looks.Looks
import platform.app.looks.Symbol
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.GroupTitle
import platform.app.looks.parts.Panel
import platform.app.looks.parts.Tone
import platform.app.looks.parts.Words
import platform.app.settings.SettingValues
import platform.app.storage.Saved
import platform.app.storage.Storage
import platform.app.texts.LocalTexts
import kotlin.time.Clock
import kotlin.time.Duration.Companion.hours
import kotlin.time.Instant

private enum class SafetyStep(
    val icon: String,
) {
    Helmet("hard-hat"),
    Tyres("circle-dot"),
    Brakes("octagon-minus"),
    Lights("lightbulb"),
    Phone("smartphone"),
}

class SafetyCheck(
    storage: Storage,
    private val settings: StateFlow<SettingValues>,
    private val clock: Clock = Clock.System,
) {
    private val saved = Saved(storage, "safety-check", String.serializer())
    private val answered = MutableStateFlow(saved.read()?.let(Instant::parseOrNull))
    private val moving = MutableStateFlow(false)

    val answeredAt: StateFlow<Instant?> = answered.asStateFlow()

    val isMoving: StateFlow<Boolean> = moving.asStateFlow()

    fun take(fix: Fix) {
        moving.value = (fix.speed ?: 0.0) * KMH_IN_METRES_PER_SECOND >= settings.value.number("report.still_kmh")
    }

    fun finish() {
        val now = clock.now()
        saved.write(now.toString())
        answered.value = now
    }

    fun isDue(): Boolean {
        val hours = settings.value.wholeNumber("safety.check_hours")
        val since = answered.value?.let { clock.now() - it }
        return hours > 0 && (since == null || since.isNegative() || since >= hours.hours)
    }
}

@Composable
fun SafetyCard(
    check: SafetyCheck,
    isWanted: Boolean,
) {
    val texts = LocalTexts.current
    val isMoving by check.isMoving.collectAsState()
    val answeredAt by check.answeredAt.collectAsState()
    val isDue = remember(answeredAt, isMoving) { check.isDue() }

    if (!isWanted || isMoving || !isDue) return

    Panel(tone = Tone.Sunk) {
        GroupTitle(texts.write("app.safety_title"))
        SafetyStep.entries.forEach {
            Row(
                horizontalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Symbol(it.icon, color = Looks.colors.main)
                Words(texts.write("app.safety_${it.name.lowercase()}"))
            }
        }
        FlowRow(horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small)) {
            ActionButton(texts.write("app.safety_done"), check::finish)
            ActionButton(texts.write("app.safety_skip"), check::finish, kind = ButtonKind.Plain)
        }
    }
}
