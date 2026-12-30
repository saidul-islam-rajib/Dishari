package platform.app.joining

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.serialization.Serializable
import platform.app.account.AccountCopy
import platform.app.account.Session
import platform.app.connection.Server
import platform.app.connection.json
import platform.app.connection.read
import platform.app.storage.Saved
import platform.app.storage.Storage

private const val RIDER = "rider"
private const val PERSON = "person"
private const val VEHICLES = "$RIDER/vehicles"
private const val LESSON = "$RIDER/lesson"
private const val WORK = "$RIDER/work-photo"

@Serializable
private data class RiderDetails(
    val city: String,
    val name: String,
    val invitedBy: String?,
)

@Serializable
private data class VehicleDetails(
    val id: String,
    val kind: String,
    val brand: String,
    val model: String,
    val color: String,
    val year: Int,
    val plate: String,
    val isOwn: Boolean,
)

@Serializable
private data class OneVehicle(
    val id: String,
)

@Serializable
private class NoDetails

class RiderBook(
    storage: Storage,
    safeStorage: Storage,
    private val session: Session,
    private val server: Server,
    val box: PaperBox,
    retrySeconds: Int,
) {
    private val savedInfo = Saved(storage, "join-info", JoinInfo.serializer())
    private val knownInfo = MutableStateFlow(savedInfo.read())
    private val riderCopy =
        AccountCopy(
            Saved(safeStorage, RIDER, OwnRiderAnswer.serializer()),
            OwnRiderAnswer(),
            session,
            retrySeconds,
        ) { session.send(RIDER, IDENTITY).read() }
    private val personCopy =
        AccountCopy(
            Saved(safeStorage, PERSON, OwnPerson.serializer()),
            OwnPerson(),
            session,
            retrySeconds,
        ) { session.send(PERSON, IDENTITY).read() }

    private val workCopy =
        AccountCopy(
            Saved(safeStorage, WORK_PHOTO.key, WorkPhotoAnswer.serializer()),
            WorkPhotoAnswer(),
            session,
            retrySeconds,
        ) { session.send(WORK, IDENTITY).read() }

    val info: StateFlow<JoinInfo?> = knownInfo.asStateFlow()

    val rider: StateFlow<OwnRiderAnswer> = riderCopy.now

    val person: StateFlow<OwnPerson> = personCopy.now

    val work: StateFlow<WorkPhotoAnswer> = workCopy.now

    suspend fun keepRiderFresh() = riderCopy.keepFresh()

    suspend fun keepPersonFresh() = personCopy.keepFresh()

    suspend fun keepWorkFresh() = workCopy.keepFresh()

    suspend fun look() {
        val fresh = server.send(IDENTITY, "join").read<JoinInfo>()
        knownInfo.value = fresh
        savedInfo.write(fresh)
        riderCopy.refresh()
        personCopy.refresh()
        workCopy.refresh()
    }

    suspend fun save(
        city: String,
        name: String,
        invitedBy: String,
    ) = change(RIDER, RiderDetails(city, name.trim(), invitedBy.trim().ifEmpty { null }))

    suspend fun save(vehicle: OwnVehicle) =
        change(
            VEHICLES,
            VehicleDetails(
                id = vehicle.id,
                kind = vehicle.kind,
                brand = vehicle.brand.trim(),
                model = vehicle.model.trim(),
                color = vehicle.color.trim(),
                year = vehicle.year,
                plate = vehicle.plate.trim(),
                isOwn = vehicle.isOwn,
            ),
        )

    suspend fun use(vehicle: OwnVehicle) = change("$VEHICLES/use", OneVehicle(vehicle.id))

    suspend fun remove(vehicle: OwnVehicle) {
        change("$VEHICLES/remove", OneVehicle(vehicle.id))
        box.drafts.value
            .filter { it.vehicleId == vehicle.id }
            .forEach(box::forget)
    }

    suspend fun send() = change("$RIDER/send", NoDetails())

    suspend fun givePaper(
        kind: PaperKind,
        vehicleId: String?,
    ) {
        riderCopy.keep(OwnRiderAnswer(box.send(kind, vehicleId, "$RIDER/papers").read()))
        box.forget(PaperDraft(kind.key, vehicleId))
    }

    suspend fun prove(kind: PaperKind) {
        personCopy.keep(box.send(kind, null, "$PERSON/national-id").read())
        box.forget(PaperDraft(kind.key))
    }

    suspend fun sendWorkPhoto(
        agrees: Boolean,
        note: String,
    ) {
        val answer =
            box.send(WORK_PHOTO, null, WORK) { draft ->
                val picture = draft.pictures.values.single()
                json(SentWorkPhoto(picture.id, agrees, note.trim().ifEmpty { null }))
            }
        workCopy.keep(answer.read())
        box.forget(PaperDraft(WORK_PHOTO.key))
    }

    suspend fun readLesson(): Lesson = session.send(LESSON, IDENTITY).read()

    suspend fun answer(answers: Map<String, Int>): LessonResult {
        val result = session.send(LESSON, IDENTITY) { json(LessonAnswers(answers)) }.read<LessonResult>()
        rider.value.rider
            ?.takeIf { result.isPassed }
            ?.let { riderCopy.keep(OwnRiderAnswer(it.copy(hasPassedLesson = true))) }
        return result
    }

    private suspend inline fun <reified T> change(
        path: String,
        details: T,
    ) = riderCopy.keep(OwnRiderAnswer(session.send(path, IDENTITY) { json(details) }.read()))
}
