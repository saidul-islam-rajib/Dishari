package platform.app.replaying

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.clearAndSetSemantics
import platform.app.Parts
import platform.app.accident.ShareSheet
import platform.app.account.Problem
import platform.app.collecting.RECORD_RIDES
import platform.app.looks.DangerSign
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.EmptyPlace
import platform.app.looks.parts.Help
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Page
import platform.app.looks.parts.RowList
import platform.app.looks.parts.Wrong
import platform.app.privacy.JSON_FILE
import platform.app.riding.OneRide
import platform.app.riding.writeAgo
import platform.app.shared.FirstLook
import platform.app.shared.Work
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import kotlin.time.Clock
import kotlin.time.Duration.Companion.milliseconds
import kotlin.time.Instant

@Composable
fun ReplayButton(
    parts: Parts,
    onOpen: () -> Unit,
) {
    val rights by parts.rights.collectAsState()
    val ride by parts.rides.now.collectAsState()

    if (RECORD_RIDES !in rights || ride != null) return
    ActionButton(LocalTexts.current.write("app.replay"), onOpen, kind = ButtonKind.Quiet, icon = "rotate-ccw")
}

@Composable
fun ReplayPage(
    parts: Parts,
    share: ShareSheet,
    language: String,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    var rides by remember { mutableStateOf<OwnRides?>(null) }
    var chosen by remember { mutableStateOf<Pair<SavedRide, ReplayedRide>?>(null) }
    var isDamaged by remember { mutableStateOf(false) }

    fun load(after: String?) =
        work.start {
            val more = parts.replays.list(after)
            rides = OwnRides(rides?.items.orEmpty() + more.items, more.hasMore)
        }

    fun replay(ride: OwnRide) =
        work.start {
            isDamaged = false

            try {
                val saved = parts.replays.open(ride.id)
                chosen = saved to parts.replays.run(saved)
            } catch (_: DamagedRide) {
                isDamaged = true
            }
        }

    LaunchedEffect(Unit) { load(null) }

    chosen?.let { (saved, replayed) ->
        ReplayResult(parts, share, saved, replayed, language) { chosen = null }
        return
    }

    Page(
        title = texts.write("app.replay"),
        help = texts.write("app.replay_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        if (rides != null) Problem(work)
        if (isDamaged) Wrong(texts.write("app.replay_damaged"))
        val known = rides

        when {
            known == null -> FirstLook(work) { load(null) }
            work.isBusy -> Help(texts.write("app.replay_working"))
            known.items.isEmpty() -> EmptyPlace(texts.write("app.replay_none"))
        }
        if (known != null) RideList(known, work, ::replay) { load(known.items.last().id) }
    }
}

@Composable
private fun RideList(
    rides: OwnRides,
    work: Work,
    onReplay: (OwnRide) -> Unit,
    onMore: () -> Unit,
) {
    val texts = LocalTexts.current

    RowList(rides.items) { ride ->
        val ago = texts.writeSince(ride.startedAt)
        ListRow(
            texts.write("app.ride_started", mapOf("ago" to ago)),
            help =
                texts.write(
                    "app.replay_length",
                    mapOf("count" to (ride.endedAt - ride.startedAt).inWholeMinutes),
                ),
            end = {
                ActionButton(
                    texts.write("app.replay_start"),
                    { onReplay(ride) },
                    kind = ButtonKind.Quiet,
                    enabled = !work.isBusy,
                )
            },
        )
    }
    if (rides.hasMore) {
        ActionButton(texts.write("app.replay_more"), onMore, kind = ButtonKind.Plain, enabled = !work.isBusy)
    }
}

@Composable
private fun ReplayResult(
    parts: Parts,
    share: ShareSheet,
    saved: SavedRide,
    replayed: ReplayedRide,
    language: String,
    onBack: () -> Unit,
) {
    val texts = LocalTexts.current
    val map by parts.holeMap.copy.collectAsState()
    val work = rememberWork()
    var hasFailed by remember { mutableStateOf(false) }
    val name = texts.write("app.replay_file")

    Page(
        title = texts.write("app.replay_result"),
        help = texts.write("app.replay_result_help"),
        back = Action(texts.write("app.back"), onBack),
    ) {
        OneRide(replayed.passes, texts.writeSince(saved.startedAt), isJudged = false)
        if (replayed.warnings.isEmpty()) Help(texts.write("app.replay_no_warning"))
        RowList(replayed.warnings) { warning ->
            val danger = parts.guide.nameOf(warning.type, map, language)
            val at = warning.atMs.milliseconds
            ListRow(
                danger,
                help =
                    texts.write(
                        "app.replay_warning_${warning.kind.name.lowercase()}",
                        mapOf(
                            "metres" to warning.metres,
                            "minutes" to at.inWholeMinutes,
                            "seconds" to at.inWholeSeconds % SECONDS_IN_MINUTE,
                        ),
                    ),
                lead = { DangerSign(warning.type, danger, Modifier.clearAndSetSemantics {}) },
            )
        }
        Help(texts.write("app.replay_file_help"))
        if (hasFailed) Wrong(texts.write("app.own_data_no_app"))
        ActionButton(
            name,
            { work.start { hasFailed = !share.open(name, name, listOf(parts.replays.keep(saved)), JSON_FILE) } },
            Modifier.fillMaxWidth(),
            ButtonKind.Quiet,
            enabled = !work.isBusy,
        )
    }
}

private const val SECONDS_IN_MINUTE = 60

private fun Texts.writeSince(at: Instant): String = writeAgo(Clock.System.now() - at)
