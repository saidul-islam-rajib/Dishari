package platform.app.shell

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Scaffold
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import platform.app.Device
import platform.app.Parts
import platform.app.account.AccountTab
import platform.app.collecting.CollectCard
import platform.app.collecting.FindCard
import platform.app.collecting.VisitCard
import platform.app.correcting.CorrectionPage
import platform.app.emergency.EMERGENCY_ICON
import platform.app.looks.Looks
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.BarButton
import platform.app.looks.parts.BarHold
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Notice
import platform.app.looks.parts.Page
import platform.app.looks.parts.Sheet
import platform.app.looks.parts.TabBar
import platform.app.maps.MapPage
import platform.app.maps.MapState
import platform.app.replaying.ReplayButton
import platform.app.replaying.ReplayPage
import platform.app.reporting.ReportPage
import platform.app.reporting.ReportState
import platform.app.riding.LastRide
import platform.app.riding.ReadyCard
import platform.app.riding.ReportButton
import platform.app.riding.RideNotesPage
import platform.app.riding.RideNow
import platform.app.riding.RideScreen
import platform.app.riding.Seat
import platform.app.settings.SettingValues
import platform.app.settings.SettingsPage
import platform.app.signals.WrittenWarning
import platform.app.support.HelpPage
import platform.app.support.Notices
import platform.app.texts.LocalTexts
import kotlin.time.Duration.Companion.seconds

enum class Tab(
    val title: String,
    val icon: String,
) {
    Map("app.map", "map"),
    Support("app.help", "headset"),
    Account("app.account", "circle-user-round"),
    Settings("app.settings", "settings"),
}

enum class MapStep { Map, Report, Correct, RideNotes, Replay }

private const val MOST_ABOVE_MAP = 0.6f
private const val MOST_NOTICES = 0.4f

@Composable
fun Shell(
    device: Device,
    parts: Parts,
    language: String,
    onEmergency: () -> Unit,
) {
    var tab by rememberSaveable { mutableStateOf(Tab.Map) }
    var step by rememberSaveable { mutableStateOf(MapStep.Map) }
    var hiddenRide by rememberSaveable { mutableStateOf<String?>(null) }
    val pages = rememberSaveableStateHolder()
    val texts = LocalTexts.current
    val settings by parts.settings.values.collectAsState()
    val ride by parts.rides.now.collectAsState()
    val preferences by device.preferences.current.collectAsState()
    val running = ride

    if (running != null && (running.facing != null || running.key != hiddenRide)) {
        val hide = { hiddenRide = running.key }
        val report = {
            tab = Tab.Map
            step = MapStep.Report
            hide()
        }

        RideScreen(
            running,
            parts,
            language,
            preferences.keepsScreenOn,
            onEmergency,
            report.takeIf { preferences.seat == Seat.Passenger },
            hide,
        )
        return
    }

    Scaffold(
        bottomBar = {
            TabBar(
                Tab.entries,
                tab,
                { texts.write(it.title) },
                Tab::icon,
                BarButton(texts.write("app.emergency_short"), EMERGENCY_ICON, onEmergency),
                BarHold(settings.wholeNumber("secret.hold_seconds").seconds) {
                    if (it == Tab.Map) parts.silentSignal.hold()
                },
            ) { tab = it }
        },
    ) { space ->
        BoxWithConstraints(Modifier.padding(space)) {
            val most = maxHeight * MOST_NOTICES

            Column(Modifier.fillMaxSize()) {
                WrittenWarning(parts.signals, settings)
                Notices(device, parts, settings, Modifier.heightIn(max = most))
                running?.let { RideStrip(it, parts) { hiddenRide = null } }

                pages.SaveableStateProvider(tab.name) {
                    when (tab) {
                        Tab.Map -> {
                            when (step) {
                                MapStep.Map -> {
                                    MapTab(device, parts, settings, language, { tab = Tab.Account }) { step = it }
                                }

                                MapStep.Report -> {
                                    ReportPage(device, parts, settings, language) { step = MapStep.Map }
                                }

                                MapStep.Correct -> {
                                    CorrectionPage(device, parts, settings, language, { tab = Tab.Account }) {
                                        step = MapStep.Map
                                    }
                                }

                                MapStep.RideNotes -> {
                                    RideNotesPage(parts) { step = MapStep.Map }
                                }

                                MapStep.Replay -> {
                                    ReplayPage(parts, device.share, language) { step = MapStep.Map }
                                }
                            }
                        }

                        Tab.Support -> {
                            HelpPage(device, parts, settings, language, onEmergency) { tab = Tab.Account }
                        }

                        Tab.Account -> {
                            AccountTab(device, parts, tab.title, language) { tab = Tab.Settings }
                        }

                        Tab.Settings -> {
                            Page(title = texts.write(tab.title), help = texts.write("${tab.title}_help")) {
                                SettingsPage(device, parts, language)
                            }
                        }
                    }
                }
            }
        }
    }
}

private val RideNow.key: String get() = startedAt.toString()

@Composable
private fun RideStrip(
    ride: RideNow,
    parts: Parts,
    onOpen: () -> Unit,
) {
    val texts = LocalTexts.current

    Notice(texts.write(ride.moment.state.text), Modifier.padding(Looks.spaces.small), icon = "bike") {
        FlowRow(
            horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
            verticalArrangement = Arrangement.spacedBy(Looks.spaces.small),
        ) {
            ActionButton(texts.write("app.ride_open"), onOpen)
            ActionButton(texts.write("app.ride_end"), parts.rides::stop, kind = ButtonKind.Quiet)
        }
    }
}

@Composable
private fun MapTab(
    device: Device,
    parts: Parts,
    settings: SettingValues,
    language: String,
    onAccount: () -> Unit,
    onStep: (MapStep) -> Unit,
) = BoxWithConstraints(Modifier.background(Looks.colors.mapLand)) {
    val most = maxHeight * MOST_ABOVE_MAP
    val ride by parts.rides.now.collectAsState()

    Column {
        MapPage(device, parts, settings, language, Modifier.weight(1f).fillMaxWidth())
        Sheet(Modifier.heightIn(max = most)) {
            if (ride == null) {
                ReadyCard(
                    device,
                    parts,
                    settings,
                    language,
                    onReport = { onStep(MapStep.Report) },
                    onCorrect = { onStep(MapStep.Correct) },
                )
            } else {
                ReportButton { onStep(MapStep.Report) }
            }
            VisitCard(device, parts, settings, language)
            if (ride == null) FindCard(parts, language)
            ReportState(device, parts, onAccount)
            MapState(parts.holeMap)
            CollectCard(parts, settings, language)
            ReplayButton(parts) { onStep(MapStep.Replay) }
            LastRide(parts, language) { onStep(MapStep.RideNotes) }
        }
    }
}
