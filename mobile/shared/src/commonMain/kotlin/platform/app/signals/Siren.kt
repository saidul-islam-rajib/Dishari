package platform.app.signals

import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import platform.app.settings.SettingValues
import kotlin.time.Duration.Companion.minutes

class Siren(
    private val voice: Voice,
    private val settings: StateFlow<SettingValues>,
) {
    private val sounding = MutableStateFlow(false)

    val isOn: StateFlow<Boolean> = sounding.asStateFlow()

    fun start() {
        if (sounding.value) return
        voice.beLoud(settings.value.number("shake.siren_loudness"))
        sounding.value = voice.startSiren()
        if (!sounding.value) voice.beNormal()
    }

    fun stop() {
        if (!sounding.value) return
        voice.stopSiren()
        voice.beNormal()
        sounding.value = false
    }

    suspend fun run(): Nothing =
        sounding.collectLatest { isOn ->
            if (isOn) {
                delay(settings.value.wholeNumber("shake.siren_minutes").minutes)
                stop()
            }
        }
}
