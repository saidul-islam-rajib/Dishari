package platform.app.holemap

import io.ktor.client.request.parameter
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import platform.app.connection.Server
import platform.app.connection.ServerRefusal
import platform.app.connection.read
import platform.app.settings.SettingValues
import platform.app.storage.Saved
import platform.app.storage.Storage
import kotlin.time.Clock
import kotlin.time.Duration.Companion.seconds

const val LIVE = "live"

class HoleMap(
    private val server: Server,
    private val storage: Storage,
    private val settings: StateFlow<SettingValues>,
    private val retrySeconds: Int,
    private val clock: Clock = Clock.System,
) {
    private val saved = Saved(storage, "map", SavedMap.serializer())
    private val lock = Mutex()
    private val current = MutableStateFlow(readSaved())
    private val fits = MutableStateFlow(true)
    private val received = mutableMapOf<String, Cell>()

    val copy: StateFlow<MapCopy> = current.asStateFlow()

    val isKept: StateFlow<Boolean> = fits.asStateFlow()

    suspend fun refresh(near: Place? = null) =
        lock.withLock {
            fits.value = true
            readIndex()
            readTypes()
            readCells(near)
            finish()
        }

    suspend fun keepFresh(findPlace: () -> Place?) {
        while (true) {
            try {
                refresh(findPlace())
            } catch (_: ServerRefusal) {
            }

            val wait = if (server.isConnected.value) settings.value.wholeNumber(REFRESH_SECONDS) else retrySeconds
            delay(wait.seconds)
        }
    }

    private suspend fun readIndex() {
        val known = current.value.saved
        val answer = server.send(LIVE, "hole-map") { known.tag?.let { headers[HttpHeaders.IfNoneMatch] = it } }

        if (answer.status != HttpStatusCode.NotModified) {
            keep(known.copy(tag = answer.headers[HttpHeaders.ETag], index = answer.read()))
        }
    }

    private suspend fun readTypes() {
        val known = current.value.saved
        val wanted = known.index?.types

        if (wanted != known.typesVersion || known.types.isEmpty()) {
            keep(known.copy(types = server.send(LIVE, "danger-types").read(), typesVersion = wanted))
        }
    }

    private suspend fun readCells(near: Place?) {
        val index = current.value.saved.index ?: return
        val missing =
            index.cells
                .filterNot { isHere(it) }
                .map { it.key }
                .nearestFirst(near, index.cellDegrees)

        for (keys in missing.chunked(settings.value.wholeNumber(AREAS_AT_ONCE))) {
            take(keys, server.send(LIVE, "hole-map/cells") { parameter("keys", keys.joinToString(",")) }.read())
        }
    }

    private fun isHere(wanted: CellVersion): Boolean = findNew(wanted) != null

    private fun findNew(wanted: CellVersion): Cell? {
        val (key, version) = wanted
        val copy = current.value
        return listOf(copy.cells[key], received[key]).firstOrNull { it?.version == version }
            ?: version
                .takeIf { it == copy.saved.waiting[key] }
                ?.let { readCell(key, it) }
                ?.also { received[key] = it }
    }

    private fun take(
        asked: List<String>,
        answer: List<Cell>,
    ) {
        answer.forEach { cell -> tryToKeep { cellFile(cell.key, cell.version).write(cell) } }
        val copy = current.value
        val index = copy.saved.index ?: return
        val versions = answer.associate { it.key to it.version }
        val (changed, new) = answer.partition { it.key in copy.cells }
        val isLate = index.cells.any { it.key in asked && versions[it.key] != it.version }

        keep(
            copy.saved.copy(
                tag = copy.saved.tag.takeUnless { isLate },
                index = index.copy(cells = index.cells.mapNotNull { it.asReceived(asked, versions) }),
                cells = copy.saved.cells + new.associate { it.key to it.version },
                waiting = copy.saved.waiting + changed.associate { it.key to it.version },
            ),
            copy.cells + new.associateBy { it.key },
        )
        changed.associateByTo(received) { it.key }
    }

    private fun CellVersion.asReceived(
        asked: List<String>,
        versions: Map<String, String>,
    ): CellVersion? = if (key in asked) versions[key]?.let { CellVersion(key, it) } else this

    private fun finish() {
        val copy = current.value
        val index = copy.saved.index ?: return
        val cells = index.cells.associate { it.key to (findNew(it) ?: return) }

        keep(
            copy.saved.copy(
                cells = cells.mapValues { it.value.version },
                waiting = emptyMap(),
                updatedAt = clock.now(),
            ),
            cells,
        )
        received.clear()
        val used = cells.values.map { it.key to it.version }.toSet()
        (copy.saved.cells.toList() + copy.saved.waiting.toList())
            .filterNot { it in used }
            .forEach { (key, version) -> tryToKeep { cellFile(key, version).write(null) } }
    }

    private fun keep(
        next: SavedMap,
        cells: Map<String, Cell> = current.value.cells,
    ) {
        tryToKeep { saved.write(next) }
        current.value = MapCopy(next, cells)
    }

    private fun tryToKeep(write: () -> Unit) {
        if (runCatching(write).isFailure) {
            fits.value = false
        }
    }

    private fun readSaved(): MapCopy {
        val known = saved.read() ?: return MapCopy()
        val cells = known.cells.mapNotNull { (key, version) -> readCell(key, version) }.associateBy { it.key }
        return MapCopy(known.copy(cells = cells.mapValues { it.value.version }), cells)
    }

    private fun readCell(
        key: String,
        version: String,
    ): Cell? = cellFile(key, version).read()

    private fun cellFile(
        key: String,
        version: String,
    ) = Saved(storage, "area.$key.$version", Cell.serializer())

    private companion object {
        const val REFRESH_SECONDS = "hole_map.refresh_seconds"
        const val AREAS_AT_ONCE = "hole_map.areas_at_once"
    }
}

private fun List<String>.nearestFirst(
    place: Place?,
    cellDegrees: Double,
): List<String> =
    if (place == null) {
        this
    } else {
        sortedBy { key -> CellPlace.read(key)?.middle(cellDegrees)?.metresTo(place) ?: Double.MAX_VALUE }
    }
