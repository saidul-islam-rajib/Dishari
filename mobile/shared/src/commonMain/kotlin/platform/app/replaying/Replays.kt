package platform.app.replaying

import io.ktor.client.request.parameter
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.io.files.Path
import kotlinx.serialization.Serializable
import platform.app.account.Session
import platform.app.collecting.SentPoint
import platform.app.connection.read
import platform.app.holemap.MapCopy
import platform.app.reporting.EVIDENCE
import platform.app.reporting.ShotFolder
import platform.app.settings.SettingValues
import kotlin.time.Instant

const val REPLAY_FILE = "replay.json"

@Serializable
data class OwnRide(
    val id: String,
    val startedAt: Instant,
    val endedAt: Instant,
)

@Serializable
data class OwnRides(
    val items: List<OwnRide>,
    val hasMore: Boolean,
)

@Serializable
private data class RideRoute(
    val startedAt: Instant,
    val points: List<SentPoint>,
)

class Replays(
    private val session: Session,
    private val folder: ShotFolder,
    private val settings: () -> SettingValues,
    private val map: () -> MapCopy,
    private val muted: () -> Set<String>,
) {
    suspend fun list(after: String? = null): OwnRides =
        session.send("rides", EVIDENCE) { after?.let { parameter("after", it) } }.read()

    suspend fun open(id: String): SavedRide {
        val route = session.send("rides/$id", EVIDENCE).read<RideRoute>()
        val points = route.points.sortedBy { it.atMs }
        return SavedRide(route.startedAt, points, settings().all, muted(), ReplayMap.around(points, map())).check()
    }

    suspend fun run(ride: SavedRide): ReplayedRide =
        withContext(Dispatchers.Default) { RideReplay(settings().all).run(ride) }

    fun keep(ride: SavedRide): Path {
        folder.write(REPLAY_FILE, ride.write().encodeToByteArray())
        return folder.find(REPLAY_FILE)
    }
}
