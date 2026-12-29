package platform.app.holemap

import kotlinx.serialization.Serializable
import platform.app.texts.DEFAULT_LANGUAGE
import kotlin.time.Instant

@Serializable
enum class Road { Main, ServiceLane, Alley }

@Serializable
enum class RoadLane { Left, Middle, Right }

@Serializable
enum class RoadHeight { Ground, Raised, Below }

@Serializable
data class Danger(
    val id: String,
    val type: String,
    val latitude: Double,
    val longitude: Double,
    val direction: Int? = null,
    val lane: RoadLane? = null,
    val road: Road = Road.Main,
    val height: RoadHeight = RoadHeight.Ground,
    val needsRoadMatch: Boolean = false,
    val depthCm: Int? = null,
    val sharpEdge: Boolean = false,
    val endsAt: Instant? = null,
) {
    val place: Place get() = Place(latitude, longitude)
}

@Serializable
data class DangerWords(
    val name: String,
    val warning: String,
    val several: String? = null,
)

@Serializable
data class DangerType(
    val key: String,
    val on: Boolean,
    val canBeMuted: Boolean,
    val texts: Map<String, DangerWords>,
    val placed: Boolean = true,
) {
    fun wordsIn(language: String): DangerWords? = texts[language] ?: texts[DEFAULT_LANGUAGE]
}

@Serializable
data class CityCondition(
    val key: String,
    val endsAt: Instant,
)
