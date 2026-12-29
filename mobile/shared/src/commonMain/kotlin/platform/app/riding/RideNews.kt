package platform.app.riding

import platform.app.settings.SettingValues
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds

enum class RideState(
    val text: String,
) {
    Warning("app.ride_on"),
    Paused("app.ride_paused"),
    NoMap("app.ride_no_map"),
}

enum class RideNews(
    val text: String,
) {
    Paused("app.news_paused"),
    NoMap("app.news_no_map"),
    Back("app.news_back"),
}

data class NewsRules(
    val pauseAfter: Duration,
    val returnAfter: Duration,
) {
    companion object {
        fun from(settings: SettingValues) =
            NewsRules(
                pauseAfter = settings.number("ride.pause_signal_seconds").seconds,
                returnAfter = settings.number("ride.return_signal_seconds").seconds,
            )
    }
}

class RideTeller(
    private val rules: NewsRules,
) {
    private var told = RideState.Warning
    private var seen = RideState.Warning
    private var since: Duration? = null

    fun take(
        state: RideState,
        at: Duration,
        hasWarning: Boolean,
    ): RideNews? {
        if (hasWarning) told = RideState.Warning
        if (state != seen || since == null) {
            seen = state
            since = at
        }

        val isLongEnough = at - (since ?: at) >= if (state == RideState.Warning) rules.returnAfter else rules.pauseAfter
        if (!isLongEnough || state == told || (state == RideState.Paused && told == RideState.NoMap)) return null

        told = state
        return when (state) {
            RideState.Warning -> RideNews.Back
            RideState.Paused -> RideNews.Paused
            RideState.NoMap -> RideNews.NoMap
        }
    }
}
