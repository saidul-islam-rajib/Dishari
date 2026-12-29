package platform.app.collecting

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.emptyFlow
import kotlinx.io.files.Path
import platform.app.settings.SettingValues
import kotlin.time.Duration
import kotlin.time.Duration.Companion.minutes

private const val BITS_IN_MEGABIT = 1_000_000

data class FilmPlan(
    val longest: Duration,
    val lines: Int,
    val frames: Int,
    val bitsPerSecond: Int,
    val shutterParts: Int,
) {
    companion object {
        fun from(settings: SettingValues) =
            FilmPlan(
                longest = settings.number("collecting.part_minutes").minutes,
                lines = settings.wholeNumber("collecting.video_lines"),
                frames = settings.wholeNumber("collecting.frames"),
                bitsPerSecond = settings.wholeNumber("collecting.megabits") * BITS_IN_MEGABIT,
                shutterParts = settings.wholeNumber("collecting.shutter_parts"),
            )
    }
}

enum class FilmEnd {
    Complete,
    Interrupted,
}

interface FilmCamera {
    val isPossible: Boolean

    val ending: String get() = "mp4"

    suspend fun askRight(): Boolean

    suspend fun film(
        path: Path,
        plan: FilmPlan,
        onStart: () -> Unit,
    ): FilmEnd

    suspend fun close()
}

object NoFilmCamera : FilmCamera {
    override val isPossible = false

    override suspend fun askRight() = false

    override suspend fun film(
        path: Path,
        plan: FilmPlan,
        onStart: () -> Unit,
    ) = FilmEnd.Interrupted

    override suspend fun close() = Unit
}

data class Motion(
    val at: Duration,
    val x: Double,
    val y: Double,
    val z: Double,
)

fun interface MotionSource {
    fun samples(): Flow<Motion>
}

object NoMotion : MotionSource {
    override fun samples(): Flow<Motion> = emptyFlow()
}
