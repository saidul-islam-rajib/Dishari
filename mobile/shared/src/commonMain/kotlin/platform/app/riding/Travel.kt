package platform.app.riding

import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import platform.app.looks.Symbol
import platform.app.looks.parts.Chips
import platform.app.looks.parts.Group
import platform.app.looks.parts.Tiles
import platform.app.settings.PreferenceStore
import platform.app.settings.SettingValues
import platform.app.texts.LocalTexts

enum class Vehicle(
    val icon: String,
) {
    Motorbike("motorbike"),
    Scooter("scooter"),
    Bicycle("bike"),
    Cng("car-taxi-front"),
    Car("car"),
    Bus("bus"),
    Truck("truck"),
    Train("train-front"),
}

enum class Seat { Driver, Passenger }

fun SettingValues.listVehicles(): List<Vehicle> =
    text("ride.vehicles").split(',').mapNotNull { name -> Vehicle.entries.find { it.name == name.trim() } }

@Composable
fun TravelChoice(
    store: PreferenceStore,
    settings: SettingValues,
) {
    val texts = LocalTexts.current
    val preferences by store.current.collectAsState()
    val vehicles = settings.listVehicles()

    if (vehicles.isEmpty()) return
    Group(texts.write("app.travel"), help = texts.write("app.travel_help")) {
        Tiles(
            vehicles,
            preferences.vehicle ?: vehicles.first(),
            { texts.write("app.vehicle.${it.name}") },
            { Symbol(it.icon) },
        ) { store.change(preferences.copy(vehicle = it)) }
        Chips(
            Seat.entries,
            preferences.seat,
            { texts.write("app.seat.${it.name}") },
        ) { store.change(preferences.copy(seat = it)) }
    }
}
