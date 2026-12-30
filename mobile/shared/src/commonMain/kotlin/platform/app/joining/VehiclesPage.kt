package platform.app.joining

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.KeyboardType
import platform.app.account.Problem
import platform.app.looks.Looks
import platform.app.looks.Symbol
import platform.app.looks.parts.Action
import platform.app.looks.parts.ActionButton
import platform.app.looks.parts.Badge
import platform.app.looks.parts.ButtonKind
import platform.app.looks.parts.Entry
import platform.app.looks.parts.Group
import platform.app.looks.parts.Help
import platform.app.looks.parts.IconBox
import platform.app.looks.parts.ListRow
import platform.app.looks.parts.Page
import platform.app.looks.parts.Panel
import platform.app.looks.parts.SwitchRow
import platform.app.looks.parts.Tiles
import platform.app.looks.vehicleIcon
import platform.app.shared.Work
import platform.app.shared.rememberWork
import platform.app.texts.LocalTexts
import platform.app.texts.Texts
import kotlin.uuid.Uuid

private const val MOST_VEHICLES = "riders.most_vehicles"
private const val YEAR_DIGITS = 4
private const val NEW = "new"

@Composable
internal fun VehiclesPage(
    joining: Joining,
    rider: OwnRider,
    onClose: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    var openId by rememberSaveable { mutableStateOf<String?>(null) }
    val opened = rider.vehicles.find { it.id == openId }

    if (rider.vehicles.isEmpty() || openId == NEW || opened != null) {
        val back = if (rider.vehicles.isEmpty()) onClose else ({ openId = null })
        VehicleForm(joining, opened, back) { if (rider.vehicles.isEmpty()) onClose() else openId = null }
        return
    }

    Page(
        title = texts.write("app.rider_vehicles"),
        help = texts.write("app.rider_vehicles_help"),
        back = Action(texts.write("app.back"), onClose),
    ) {
        Problem(work)
        rider.vehicles.forEach { vehicle -> VehiclePanel(joining, vehicle, work) { openId = vehicle.id } }
        if (rider.vehicles.size < joining.settings.wholeNumber(MOST_VEHICLES)) {
            ActionButton(
                texts.write("app.vehicle_add"),
                { openId = NEW },
                Modifier.fillMaxWidth(),
                ButtonKind.Quiet,
                "plus",
            )
        }
    }
}

private fun Texts.vehicle(kind: String): String = "app.vehicle.$kind".let { if (knows(it)) write(it) else kind }

@Composable
private fun VehiclePanel(
    joining: Joining,
    vehicle: OwnVehicle,
    work: Work,
    onChange: () -> Unit,
) {
    val texts = LocalTexts.current
    val named = mapOf("plate" to vehicle.plate)

    Panel {
        ListRow(
            vehicle.plate,
            help = "${texts.vehicle(vehicle.kind)}, ${vehicle.brand} ${vehicle.model}, ${vehicle.color}",
            lead = { IconBox(vehicleIcon(vehicle.kind)) },
        )
        if (vehicle.isInUse) Badge(texts.write("app.vehicle_in_use"), icon = "check")
        ActionButton(
            texts.write("app.vehicle_change", named),
            onChange,
            Modifier.fillMaxWidth(),
            ButtonKind.Quiet,
            enabled = !work.isBusy,
        )
        if (!vehicle.isInUse) {
            ActionButton(
                texts.write("app.vehicle_use", named),
                { work.start { joining.book.use(vehicle) } },
                Modifier.fillMaxWidth(),
                enabled = !work.isBusy,
            )
            ActionButton(
                texts.write("app.vehicle_remove", named),
                { work.start { joining.book.remove(vehicle) } },
                Modifier.fillMaxWidth(),
                ButtonKind.Plain,
                enabled = !work.isBusy,
            )
        }
    }
}

@Composable
private fun VehicleForm(
    joining: Joining,
    known: OwnVehicle?,
    onClose: () -> Unit,
    onDone: () -> Unit,
) {
    val texts = LocalTexts.current
    val work = rememberWork()
    val id = rememberSaveable { known?.id ?: Uuid.random().toString() }
    val kinds = (listOfNotNull(known?.kind) + joining.info.vehicles.map { it.vehicle }).distinct()
    var kind by rememberSaveable { mutableStateOf(known?.kind ?: kinds.firstOrNull().orEmpty()) }
    var brand by rememberSaveable { mutableStateOf(known?.brand.orEmpty()) }
    var model by rememberSaveable { mutableStateOf(known?.model.orEmpty()) }
    var color by rememberSaveable { mutableStateOf(known?.color.orEmpty()) }
    var year by rememberSaveable { mutableStateOf(known?.year?.toString().orEmpty()) }
    var plate by rememberSaveable { mutableStateOf(known?.plate.orEmpty()) }
    var isOwn by rememberSaveable { mutableStateOf(known?.isOwn ?: true) }
    val isFull = listOf(kind, brand, model, color, plate).all(String::isNotBlank) && year.length == YEAR_DIGITS

    Page(
        title = texts.write("app.rider_vehicle"),
        back = Action(texts.write("app.back"), onClose),
        foot = {
            Problem(work)
            ActionButton(
                texts.write("app.save"),
                {
                    work.start {
                        joining.book.save(
                            OwnVehicle(id, kind, brand, model, color, year.toInt(), plate, isOwn),
                        )
                        onDone()
                    }
                },
                Modifier.fillMaxWidth(),
                enabled = isFull && !work.isBusy,
            )
        },
    ) {
        Group(texts.write("app.vehicle_kind")) {
            Tiles(kinds, kind, texts::vehicle, { Symbol(vehicleIcon(it), size = Looks.spaces.huge) }) { kind = it }
        }
        Entry(texts.write("app.vehicle_plate"), plate, help = texts.write("app.vehicle_plate_help")) { plate = it }
        Entry(texts.write("app.vehicle_brand"), brand) { brand = it }
        Entry(texts.write("app.vehicle_model"), model) { model = it }
        Entry(texts.write("app.vehicle_color"), color) { color = it }
        Entry(texts.write("app.vehicle_year"), year, keyboard = KeyboardType.Number) {
            year = it.filter(Char::isDigit).take(YEAR_DIGITS)
        }
        SwitchRow(texts.write("app.vehicle_own"), isOwn, help = texts.write("app.vehicle_own_help")) { isOwn = it }
        if (!isOwn) Help(texts.write("app.vehicle_letter"))
    }
}
