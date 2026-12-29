package platform.app.collecting

import kotlinx.io.IOException
import kotlinx.io.Sink
import kotlinx.io.buffered
import kotlinx.io.files.FileSystem
import kotlinx.io.files.Path
import kotlinx.io.files.SystemFileSystem
import kotlinx.io.readString
import kotlinx.io.writeString
import kotlinx.serialization.Serializable
import platform.app.files.tolerantJson
import platform.app.riding.Fix
import kotlin.math.roundToInt
import kotlin.time.Duration
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Duration.Companion.seconds
import kotlin.time.Instant
import kotlin.uuid.Uuid

@Serializable
data class FilmPart(
    val file: String,
    val startedMs: Long,
    val endedMs: Long? = null,
    val id: String = "",
    val isSent: Boolean = false,
)

@Serializable
data class RideNotes(
    val id: String,
    val startedAt: Instant,
    val endedAt: Instant? = null,
    val parts: List<FilmPart> = emptyList(),
    val owner: String? = null,
    val partBytes: Int? = null,
)

class RideRecord(
    val points: List<SentPoint>,
    val bumps: List<BumpNote>,
)

@Serializable
data class BumpNote(
    val atMs: Long,
    val latitude: Double,
    val longitude: Double,
    val accuracyMetres: Double,
    val speed: Double,
    val strength: Double,
    val startsDown: Boolean,
    val shape: List<Double>,
)

class RideBook(
    val folder: Path,
    started: RideNotes,
    private val origin: Duration,
    bumpRules: BumpRules,
    private val files: FileSystem = SystemFileSystem,
) {
    private val places = files.sink(Path(folder, PLACES)).buffered()
    private val bumps = files.sink(Path(folder, BUMPS)).buffered()
    private val finder = BumpFinder(bumpRules)
    private var writtenAt = origin

    var notes = started
        private set

    init {
        keep(started)
    }

    fun take(fix: Fix) {
        if (fix.at < origin) return
        val values =
            listOf(
                timeOf(fix.at),
                fix.place.latitude,
                fix.place.longitude,
                fix.accuracyMetres,
                fix.speed,
                fix.direction,
                if (fix.isPretended) 1 else 0,
            )
        places.writeLine(values)
        note(finder.take(fix))
        flushIfDue(fix.at)
    }

    fun take(motion: Motion) {
        if (motion.at >= origin) note(finder.take(motion))
    }

    fun nameNextPart(ending: String): Path = Path(folder, "video-${notes.parts.size + 1}.$ending")

    fun startPart(
        path: Path,
        at: Duration,
    ) = keep(notes.copy(parts = notes.parts + FilmPart(path.name, timeOf(at), id = Uuid.random().toString())))

    fun endPart(
        path: Path,
        at: Duration,
    ) = keep(notes.copy(parts = notes.parts.map { if (it.file == path.name) it.copy(endedMs = timeOf(at)) else it }))

    fun end(at: Instant) {
        places.close()
        bumps.close()
        keep(notes.copy(endedAt = at))
    }

    private fun flushIfDue(at: Duration) {
        if (at - writtenAt < WRITE_EVERY) return
        writtenAt = at
        places.flush()
        bumps.flush()
    }

    private fun note(found: List<Bump>) =
        found.forEach {
            val line =
                BumpNote(
                    atMs = timeOf(it.at),
                    latitude = it.point.place.latitude,
                    longitude = it.point.place.longitude,
                    accuracyMetres = it.point.accuracyMetres,
                    speed = it.point.speed.short(),
                    strength = it.strength.short(),
                    startsDown = it.startsDown,
                    shape = it.shape.map(Double::short),
                )
            bumps.writeString(tolerantJson.encodeToString(line) + "\n")
        }

    private fun timeOf(at: Duration) = (at - origin).inWholeMilliseconds

    private fun keep(next: RideNotes) {
        notes = next
        writeNotes(files, folder, next)
    }

    companion object {
        const val PLACES = "places.csv"
        const val BUMPS = "bumps.jsonl"
        private val WRITE_EVERY = 1.seconds
    }
}

class RideShelf(
    private val folder: Path,
    private val files: FileSystem = SystemFileSystem,
) {
    private var open: RideBook? = null

    val path: Path get() = folder

    fun begin(
        startedAt: Instant,
        origin: Duration,
        bumpRules: BumpRules,
        owner: String? = null,
    ): RideBook {
        val id = Uuid.random().toString()
        val own = Path(folder, id)
        files.createDirectories(own)
        return RideBook(own, RideNotes(id, startedAt, owner = owner), origin, bumpRules, files).also { open = it }
    }

    fun end(at: Instant) {
        val ended = open
        open = null
        ended?.end(at)
    }

    fun take(fix: Fix) {
        try {
            open?.take(fix)
        } catch (_: IOException) {
        }
    }

    fun finished(): List<RideNotes> = list().filter { it.endedAt != null }

    fun repair() =
        list().filter { it.endedAt == null && it.id != open?.notes?.id }.forEach { notes ->
            val own = Path(folder, notes.id)
            val whole = notes.parts.filter { it.endedMs != null }
            notes.parts.minus(whole.toSet()).forEach { files.delete(Path(own, it.file), mustExist = false) }
            val seconds = lastTimeIn(Path(own, RideBook.PLACES))
            writeNotes(files, own, notes.copy(parts = whole, endedAt = notes.startedAt + seconds))
        }

    fun find(id: String) = Path(folder, id)

    fun change(
        id: String,
        change: (RideNotes) -> RideNotes,
    ) {
        try {
            readNotes(find(id))?.let { writeNotes(files, find(id), change(it)) }
        } catch (_: IOException) {
        }
    }

    fun read(ride: RideNotes): RideRecord {
        val own = find(ride.id)
        return RideRecord(
            readLines(Path(own, RideBook.PLACES), ::readPoint),
            readLines(Path(own, RideBook.BUMPS)) { tolerantJson.decodeFromString<BumpNote>(it) },
        )
    }

    fun remove(id: String) {
        val own = find(id)
        if (!files.exists(own)) return
        files.list(own).forEach { files.delete(it, mustExist = false) }
        files.delete(own, mustExist = false)
    }

    private fun list(): List<RideNotes> =
        if (files.exists(folder)) {
            files.list(folder).mapNotNull { readNotes(it) }.sortedBy { it.startedAt }
        } else {
            emptyList()
        }

    private fun readNotes(own: Path): RideNotes? =
        try {
            tolerantJson.decodeFromString<RideNotes>(read(Path(own, NOTES)))
        } catch (_: IOException) {
            null
        } catch (_: IllegalArgumentException) {
            null
        }

    private fun lastTimeIn(path: Path): Duration =
        try {
            read(path)
                .lineSequence()
                .mapNotNull { it.substringBefore(SEPARATOR).toLongOrNull() }
                .lastOrNull()
        } catch (_: IOException) {
            null
        }?.milliseconds ?: Duration.ZERO

    private fun <T : Any> readLines(
        path: Path,
        read: (String) -> T?,
    ): List<T> =
        read(path).lines().mapNotNull {
            try {
                read(it)
            } catch (_: IllegalArgumentException) {
                null
            }
        }

    private fun readPoint(line: String): SentPoint? {
        val values = line.split(SEPARATOR)
        if (values.size != POINT_VALUES) return null
        return SentPoint(
            atMs = values[0].toLong(),
            latitude = values[1].toDouble(),
            longitude = values[2].toDouble(),
            accuracyMetres = values[3].toDouble(),
            speed = values[4].toDoubleOrNull(),
            direction = values[5].toDoubleOrNull()?.roundToInt(),
            pretended = values[6] == "1",
        )
    }

    private fun read(path: Path) = files.source(path).buffered().use { it.readString() }
}

private const val NOTES = "ride.json"
private const val SEPARATOR = ","
private const val POINT_VALUES = 7
private const val PRECISION = 1000

private fun Double.short(): Double = kotlin.math.round(this * PRECISION) / PRECISION

private fun Sink.writeLine(values: List<Any?>) =
    writeString(
        values.joinToString(SEPARATOR, postfix = "\n") {
            "${it ?: ""}"
        },
    )

private fun writeNotes(
    files: FileSystem,
    folder: Path,
    notes: RideNotes,
) {
    val next = Path(folder, "$NOTES.next")
    files.sink(next).buffered().use { it.writeString(tolerantJson.encodeToString(notes)) }
    files.atomicMove(next, Path(folder, NOTES))
}
