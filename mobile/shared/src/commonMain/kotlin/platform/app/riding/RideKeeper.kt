package platform.app.riding

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.io.IOException
import kotlinx.serialization.Serializable
import platform.app.holemap.MapCopy
import platform.app.holemap.Place
import platform.app.settings.SettingValues
import platform.app.signals.Delivery
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Duration
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant

@Serializable
data class RideNote(
    val startedAt: Instant,
    val seenAt: Instant,
    val settings: Map<String, String>,
)

data class RideNow(
    val startedAt: Instant,
    val moment: RideMoment,
    val facing: Facing? = null,
)

fun interface Elapsed {
    fun now(): Duration
}

class RideKeeper(
    private val settings: StateFlow<SettingValues>,
    private val map: StateFlow<MapCopy>,
    private val storage: Storage,
    private val elapsed: Elapsed,
    private val clock: Clock = Clock.System,
    private val findMuted: () -> Set<String> = { emptySet() },
    private val readBattery: () -> Int? = { null },
    private val onEnd: (RideCounts) -> Unit = {},
    private val onFix: (Fix) -> Unit = {},
    private val onStart: () -> Unit = {},
    private val onWarning: (Warning) -> Unit = {},
    private val onPass: (List<Pass>) -> Unit = {},
) {
    private class Running(
        val startedAt: Instant,
        val settings: SettingValues,
        var movedAt: Duration,
        battery: Int?,
        restarts: Int,
    ) {
        val ride = Ride(RideRules.from(settings))
        val passes = PassWatch(settings.number("passes.near_metres"), SpeedRules.from(settings))
        val teller = RideTeller(ride.rules.news)
        val tally = RideTally(movedAt, ride.rules.news.pauseAfter, battery, restarts)
        val stopAfter = settings.number("ride.stop_minutes").minutes
        val noteEvery = settings.number("ride.note_seconds").seconds
        var notedAt: Instant? = null
    }

    private val saved = Saved(storage, "ride", RideNote.serializer())
    private val current = MutableStateFlow<RideNow?>(null)
    private val said = MutableSharedFlow<Warning>(extraBufferCapacity = MOST_WAITING)
    private val told = MutableSharedFlow<RideNews>(extraBufferCapacity = MOST_WAITING)
    private val stoppedBefore = MutableStateFlow(storage.read(STOPPED) != null)
    private var running: Running? = null
    private var watcher: PositionFilter? = null
    private var fastSince: Duration? = null

    val now: StateFlow<RideNow?> = current.asStateFlow()

    val warnings: SharedFlow<Warning> = said.asSharedFlow()

    val news: SharedFlow<RideNews> = told.asSharedFlow()

    val wasStopped: StateFlow<Boolean> = stoppedBefore.asStateFlow()

    var lastPlace: Place? = null
        private set

    init {
        resume()
    }

    fun start() {
        if (running == null) {
            onStart()
            begin(clock.now(), settings.value)
        }
    }

    fun stop() {
        val ended = running
        running = null
        watcher = null
        fastSince = null
        current.value = null
        saved.write(null)
        ended?.let {
            note(it, it.passes.finish())
            onEnd(it.tally.finish(readBattery()))
        }
    }

    fun count(delivery: Delivery) {
        running?.tally?.count(delivery)
    }

    fun forgetStop() = rememberStop(null)

    fun take(fix: Fix) {
        if (!fix.isReal) return
        lastPlace = fix.place
        onFix(fix)
        val active = running

        if (active != null) {
            active.ride.take(fix)
        } else if (isMovingFast(fix)) {
            start()
            running?.ride?.take(fix)
        }
    }

    fun check(): Warning? {
        val active = running ?: return null
        val at = elapsed.now()
        val muted = findMuted()
        val known = map.value
        val moment = active.ride.check(at, clock.now(), known, muted)
        val isMoving =
            moment.position?.let { it.isSteady && it.speed >= active.ride.rules.position.stillSpeed } ?: false
        if (isMoving) active.movedAt = at
        active.tally.take(at, moment.state, isMoving)
        moment.warning?.let {
            active.tally.count(it.kind)
            onWarning(it)
        }
        note(
            active,
            active.passes.take(
                moment,
                known.activeDangers(clock.now()),
                { it.type in muted && known.types[it.type]?.canBeMuted == true },
                clock.now(),
            ),
        )

        if (at - active.movedAt >= active.stopAfter) {
            stop()
            return null
        }

        note(active)
        current.value = RideNow(active.startedAt, moment, current.value?.facing.next(moment))
        active.teller.take(moment.state, at, moment.warning != null)?.let(told::tryEmit)
        return moment.warning
    }

    suspend fun run() {
        while (true) {
            now.first { it != null }
            check()?.let { said.emit(it) }
            running?.let { delay(it.ride.rules.distance.checkEvery) }
        }
    }

    private fun isMovingFast(fix: Fix): Boolean {
        val values = settings.value
        val filter = watcher ?: PositionFilter(PositionRules.from(values)).also { watcher = it }
        filter.take(fix)
        val position = filter.positionAt(fix.at) ?: return false
        val isFast = position.isSteady && position.speed >= values.number("ride.start_kmh") / KMH_IN_METRES_PER_SECOND
        fastSince = if (isFast) fastSince ?: fix.at else null
        return fastSince?.let { fix.at - it >= values.number("ride.start_seconds").seconds } ?: false
    }

    private fun begin(
        startedAt: Instant,
        values: SettingValues,
        restarts: Int = 0,
    ) {
        val next = Running(startedAt, SettingValues(values.all), elapsed.now(), readBattery(), restarts)
        running = next
        watcher = null
        fastSince = null
        current.value = RideNow(startedAt, RideMoment(null))
        note(next)
    }

    private fun note(
        active: Running,
        passes: List<Pass>,
    ) {
        passes.forEach(active.tally::count)
        onPass(passes)
    }

    private fun note(active: Running) {
        val now = clock.now()
        val isDue = active.notedAt?.let { (now - it).absoluteValue >= active.noteEvery } ?: true

        if (isDue) {
            active.notedAt = now

            try {
                saved.write(RideNote(active.startedAt, now, active.settings.all))
            } catch (_: IOException) {
            }
        }
    }

    private fun resume() {
        val note = saved.read() ?: return
        rememberStop(STOPPED)
        val values = SettingValues(settings.value.all, note.settings)
        val away = clock.now() - note.seenAt

        if (away in Duration.ZERO..values.number("ride.stop_minutes").minutes) {
            begin(note.startedAt, values, restarts = 1)
        } else {
            saved.write(null)
        }
    }

    private fun rememberStop(value: String?) {
        storage.write(STOPPED, value)
        stoppedBefore.value = value != null
    }

    private companion object {
        const val STOPPED = "ride-stopped"
        const val MOST_WAITING = 8
    }
}
