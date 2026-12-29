package platform.app.riding

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.keepScreenOn
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import platform.app.Parts
import platform.app.collecting.FilmState
import platform.app.looks.Looks
import platform.app.looks.Symbol
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Headline
import platform.app.looks.parts.RoundButton
import platform.app.looks.parts.Strong
import platform.app.looks.parts.Tone
import platform.app.looks.parts.back
import platform.app.looks.parts.ink
import platform.app.signals.warningIn
import platform.app.texts.LocalTexts
import kotlin.math.roundToInt

@Composable
fun RideScreen(
    ride: RideNow,
    parts: Parts,
    language: String,
    keepsScreenOn: Boolean,
    onHide: () -> Unit,
) {
    val texts = LocalTexts.current
    val map by parts.holeMap.copy.collectAsState()
    val isRecording by parts.collecting.isRecording.collectAsState()
    val film by parts.collecting.film.collectAsState()
    val facing = ride.facing
    val tone = if (facing == null) Tone.Deep else Tone.Alarm

    CompositionLocalProvider(LocalContentColor provides tone.ink) {
        RideFrame(
            Modifier
                .fillMaxSize()
                .then(if (keepsScreenOn) Modifier.keepScreenOn() else Modifier)
                .background(tone.back)
                .safeDrawingPadding(),
            words = {
                if (facing == null) {
                    Quiet(ride.moment.state, isRecording, film, onHide)
                } else {
                    Ahead(facing, map.types[facing.type]?.warningIn(language, facing.isSeveral) ?: facing.type)
                }
            },
            road = { Road(facing, parts.guide.nameOf(facing?.type.orEmpty(), map, language)) },
            foot = {
                Foot(
                    ride.moment.position?.speed,
                    if (isRecording) {
                        Action(texts.write("app.collect_stop"), parts.collecting::stop)
                    } else {
                        Action(texts.write("app.ride_end"), parts.rides::stop)
                    },
                )
            },
        )
    }
}

@Composable
private fun Quiet(
    state: RideState,
    isRecording: Boolean,
    film: FilmState,
    onHide: () -> Unit,
) {
    val texts = LocalTexts.current
    val isWarning = state == RideState.Warning

    Row(
        horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Symbol(if (isWarning) "volume-2" else "circle-alert", color = Looks.colors.warn)
        Strong(
            texts.write(state.text),
            Modifier.weight(1f).semantics { liveRegion = LiveRegionMode.Polite },
        )
        RoundButton("map", texts.write("app.ride_show_map"), onHide, kind = ButtonKind.Deep)
    }
    Headline(texts.write(if (isRecording) "app.collect_recording" else "app.ride_watch"))
    if (isRecording && film.isProblem) {
        Strong(texts.write(film.text), Modifier.semantics { liveRegion = LiveRegionMode.Assertive })
    }
}

@Composable
private fun Ahead(
    facing: Facing,
    warning: String,
) {
    val texts = LocalTexts.current

    FlowRow(
        Modifier.semantics(mergeDescendants = true) {},
        horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
    ) {
        Text(facing.shownMetres.toString(), Modifier.alignByBaseline(), style = Looks.letters.warning)
        Text(texts.write("app.metres"), Modifier.alignByBaseline(), style = Looks.letters.headline)
    }
    Headline(warning, Modifier.semantics { liveRegion = LiveRegionMode.Assertive })
}

@Composable
private fun Foot(
    speed: Double?,
    end: Action,
) = CompositionLocalProvider(LocalContentColor provides Tone.Deep.ink) {
    FlowRow(
        Modifier.fillMaxWidth().background(Tone.Deep.back).padding(Looks.spaces.wide),
        horizontalArrangement = Arrangement.SpaceBetween,
        itemVerticalAlignment = Alignment.CenterVertically,
    ) {
        Row(
            Modifier.semantics(mergeDescendants = true) {},
            horizontalArrangement = Arrangement.spacedBy(Looks.spaces.small),
        ) {
            speed?.let {
                Text(
                    (it * KMH_IN_METRES_PER_SECOND).roundToInt().toString(),
                    Modifier.alignByBaseline(),
                    style = Looks.letters.number,
                )
                Text(
                    LocalTexts.current.write("app.kmh"),
                    Modifier.alignByBaseline(),
                    style = Looks.letters.large,
                )
            }
        }
        ActionButton(end.name, end.run, kind = ButtonKind.Warn)
    }
}

@Composable
private fun RideFrame(
    modifier: Modifier,
    words: @Composable () -> Unit,
    road: @Composable () -> Unit,
    foot: @Composable () -> Unit,
) = Splitting(
    modifier,
    first = {
        Column(
            Modifier
                .fillMaxWidth()
                .verticalScroll(rememberScrollState())
                .padding(Looks.spaces.wide),
            verticalArrangement = Arrangement.spacedBy(Looks.spaces.medium),
        ) { words() }
    },
    middle = { Box(Modifier.fillMaxSize()) { road() } },
    last = foot,
)
