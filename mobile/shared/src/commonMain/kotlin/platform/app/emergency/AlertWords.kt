package platform.app.emergency

import kotlinx.coroutines.flow.StateFlow
import kotlinx.datetime.TimeZone
import kotlinx.datetime.TimeZoneContext
import platform.app.files.AppFiles
import platform.app.settings.SettingValues
import platform.app.texts.clock
import platform.app.texts.readTexts

class AlertWords(
    private val files: AppFiles,
    private val settings: StateFlow<SettingValues>,
    private val zone: () -> TimeZone = TimeZoneContext.System::currentTimeZone,
) {
    suspend fun write(alert: RaisedAlert): String {
        val texts = files.readTexts(alert.language)
        val values = settings.value
        val where =
            alert.place?.let { place ->
                val latitude = place.latitude.toFiveDecimals()
                val longitude = place.longitude.toFiveDecimals()
                texts.write(
                    "message.alert_place",
                    mapOf(
                        "place" to (place.words ?: "$latitude, $longitude"),
                        "link" to
                            values
                                .text("emergency.map_link")
                                .replace("{latitude}", latitude)
                                .replace("{longitude}", longitude),
                    ),
                )
            } ?: texts.write("message.alert_without_place")

        return texts.write(
            "message.phone_${alert.source.name.lowercase()}",
            mapOf(
                "time" to texts.clock(alert.raisedAt, zone()),
                "where" to where,
                "emergency" to settings.value.emergencyNumber(),
            ),
        )
    }
}
