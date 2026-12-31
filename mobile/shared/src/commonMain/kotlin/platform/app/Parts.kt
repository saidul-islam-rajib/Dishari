package platform.app

import io.ktor.client.engine.HttpClientEngine
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.firstOrNull
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withTimeoutOrNull
import kotlinx.io.files.Path
import platform.app.accident.AccidentBook
import platform.app.accident.AccidentRules
import platform.app.accident.NoShareSheet
import platform.app.accident.ShareSheet
import platform.app.account.AnswerSender
import platform.app.account.NoPhoneLock
import platform.app.account.OwnAge
import platform.app.account.OwnNumber
import platform.app.account.OwnRights
import platform.app.account.OwnSteps
import platform.app.account.PhoneLock
import platform.app.account.QuickSignIn
import platform.app.account.SecondLock
import platform.app.account.Session
import platform.app.account.SignUp
import platform.app.agreements.Agreement
import platform.app.agreements.Agreements
import platform.app.agreements.Answers
import platform.app.agreements.LOCATION
import platform.app.agreements.readAgreements
import platform.app.collecting.Collecting
import platform.app.collecting.FilmCamera
import platform.app.collecting.FindBox
import platform.app.collecting.MotionSource
import platform.app.collecting.NoFilmCamera
import platform.app.collecting.NoMotion
import platform.app.collecting.RideBox
import platform.app.collecting.RideRecorder
import platform.app.collecting.RideShelf
import platform.app.connection.AppDetails
import platform.app.connection.Install
import platform.app.connection.NetworkWatch
import platform.app.connection.PhoneSystem
import platform.app.connection.RandomBytes
import platform.app.connection.Server
import platform.app.connection.SteadyNetwork
import platform.app.connection.readApp
import platform.app.emergency.AlertBox
import platform.app.emergency.AlertSource
import platform.app.emergency.AlertWords
import platform.app.emergency.ContactBook
import platform.app.emergency.CrashAlarm
import platform.app.emergency.CrashQuestion
import platform.app.emergency.CrashWatch
import platform.app.emergency.MedicalBook
import platform.app.emergency.NoSms
import platform.app.emergency.NoVolumeKeys
import platform.app.emergency.NumberBook
import platform.app.emergency.PhoneSms
import platform.app.emergency.SHAKE_RULES
import platform.app.emergency.SecretSignal
import platform.app.emergency.ShakeWatch
import platform.app.emergency.VolumeKeys
import platform.app.emergency.Whereabouts
import platform.app.emergency.describe
import platform.app.files.AppFiles
import platform.app.files.BuiltInFiles
import platform.app.files.tolerantJson
import platform.app.holemap.HoleMap
import platform.app.joining.PaperBox
import platform.app.joining.RiderBook
import platform.app.location.Access
import platform.app.location.LocationAccess
import platform.app.looks.Design
import platform.app.looks.SymbolList
import platform.app.looks.readDesign
import platform.app.looks.readSymbols
import platform.app.maps.MapAdapter
import platform.app.maps.TEST_MAP
import platform.app.maps.TestMap
import platform.app.money.MoneyBook
import platform.app.privacy.OwnData
import platform.app.privacy.PrivacyFacts
import platform.app.privacy.readPrivacy
import platform.app.replaying.Replays
import platform.app.reporting.Camera
import platform.app.reporting.FileSender
import platform.app.reporting.LaterSending
import platform.app.reporting.NoCamera
import platform.app.reporting.NoLaterSending
import platform.app.reporting.ReportBox
import platform.app.reporting.ReportGuide
import platform.app.reporting.SendRules
import platform.app.reporting.SharedLater
import platform.app.reporting.ShotFolder
import platform.app.reporting.readReportGuide
import platform.app.riding.CalmPhone
import platform.app.riding.Elapsed
import platform.app.riding.LocationSource
import platform.app.riding.NoBackground
import platform.app.riding.NoLocations
import platform.app.riding.PassNotes
import platform.app.riding.PhoneState
import platform.app.riding.RideBackground
import platform.app.riding.RideKeeper
import platform.app.riding.RideReports
import platform.app.riding.RideWatch
import platform.app.riding.SafetyCheck
import platform.app.riding.SuddenMoves
import platform.app.riding.Trail
import platform.app.riding.WrongWarnings
import platform.app.settings.PreferenceStore
import platform.app.settings.RemoteSettings
import platform.app.settings.SavedPreferences
import platform.app.settings.SettingValues
import platform.app.shared.WaitingTimes
import platform.app.shared.readWaitingTimes
import platform.app.signals.NoVibration
import platform.app.signals.NoVoice
import platform.app.signals.Signals
import platform.app.signals.Siren
import platform.app.signals.Vibration
import platform.app.signals.Voice
import platform.app.storage.Storage
import platform.app.support.PhonePart
import platform.app.support.PhoneParts
import platform.app.support.RealMessages
import platform.app.support.SharedWork
import platform.app.support.TalkBox
import platform.app.support.Update
import platform.app.support.VisitBook
import platform.app.texts.DEFAULT_LANGUAGE
import platform.app.texts.chooseLanguage
import platform.app.texts.nameLanguages
import platform.app.texts.readTexts
import kotlin.time.Duration.Companion.seconds
import kotlin.time.TimeSource

private const val MEGABYTE = 1024 * 1024

class Device(
    val system: PhoneSystem,
    val model: String?,
    val engine: HttpClientEngine,
    val storage: Storage,
    val safeStorage: Storage,
    val mapStorage: Storage,
    val random: RandomBytes,
    val location: LocationAccess,
    val locations: LocationSource = NoLocations,
    val background: RideBackground = NoBackground,
    val voice: Voice = NoVoice,
    val vibration: Vibration = NoVibration,
    val phone: PhoneState = CalmPhone,
    val askForNotices: () -> Unit = {},
    val phoneLanguage: () -> String = { DEFAULT_LANGUAGE },
    maps: Map<String, MapAdapter> = emptyMap(),
    missingParts: Set<PhonePart> = emptySet(),
    val camera: Camera = NoCamera,
    val shots: ShotFolder = ShotFolder(Path("reports")),
    val accidents: ShotFolder = ShotFolder(Path("accidents")),
    val papers: ShotFolder = ShotFolder(Path("papers")),
    val ownData: ShotFolder = ShotFolder(Path("own-data")),
    val share: ShareSheet = NoShareSheet,
    val sms: PhoneSms = NoSms,
    val network: NetworkWatch = SteadyNetwork,
    val laterSending: LaterSending = NoLaterSending,
    val filmCamera: FilmCamera = NoFilmCamera,
    val motion: MotionSource = NoMotion,
    val volumeKeys: VolumeKeys = NoVolumeKeys,
    val lock: PhoneLock = NoPhoneLock,
    val shelf: RideShelf = RideShelf(Path("rides")),
    val files: AppFiles = BuiltInFiles,
    val elapsed: Elapsed = Elapsed(TimeSource.Monotonic.markNow()::elapsedNow),
) {
    val preferences: PreferenceStore = SavedPreferences(storage)
    val answers = Answers(storage)
    val parts = PhoneParts(storage, missingParts)
    val maps = maps + (TEST_MAP to TestMap)
    private val opening = Mutex()
    private var opened: Parts? = null

    suspend fun open(): Parts = opening.withLock { opened ?: createParts().also { opened = it } }

    fun isLocated() = answers.given.value.isAccepted(LOCATION) && location.state.value == Access.Exact

    fun prepareRide() {
        if (isLocated()) background.keepReady() else background.rest()
    }
}

class Parts(
    val app: AppDetails,
    val waiting: WaitingTimes,
    val design: Design,
    val symbols: SymbolList,
    val languages: Map<String, String>,
    val server: Server,
    val install: Install,
    val settings: RemoteSettings,
    val holeMap: HoleMap,
    val rides: RideKeeper,
    val agreements: Agreements,
    val session: Session,
    val age: OwnAge,
    val number: OwnNumber,
    val steps: OwnSteps,
    val signUp: SignUp,
    val update: Update,
    val signals: Signals,
    val watch: RideWatch,
    val guide: ReportGuide,
    val reports: ReportBox,
    val trail: Trail,
    val warnings: WrongWarnings,
    val passes: PassNotes,
    val recorder: RideRecorder,
    val rideBox: RideBox,
    val collecting: Collecting,
    val rights: StateFlow<Set<String>>,
    val numbers: NumberBook,
    val contacts: ContactBook,
    val alerts: AlertBox,
    val talks: TalkBox,
    val visits: VisitBook,
    val realMessages: RealMessages,
    val finds: FindBox,
    val secondLock: SecondLock,
    val quick: QuickSignIn,
    val privacy: PrivacyFacts,
    val ownData: OwnData,
    val replays: Replays,
    val accidents: AccidentBook,
    val joining: RiderBook,
    val money: MoneyBook,
    val crash: CrashQuestion,
    val shake: ShakeWatch,
    val shakeQuestion: CrashQuestion,
    val silentSignal: SecretSignal,
    val siren: Siren,
    val medical: MedicalBook,
    val sms: PhoneSms,
    val whereabouts: Whereabouts,
    val safety: SafetyCheck,
    val work: SharedWork,
)

private suspend fun Device.createParts(): Parts {
    val app = files.readApp()
    val update = Update(storage, app.version)
    val server = Server(engine, app, system, update)

    val install = Install(safeStorage, random, server, app, system)
    val session = Session(safeStorage, server)

    val settings =
        RemoteSettings(
            server,
            storage,
            tolerantJson.decodeFromString(files.read("settings.json")),
            app.retrySeconds,
        )

    val holeMap = HoleMap(server, mapStorage, settings.values, app.retrySeconds)

    val age = OwnAge(session, server, install)
    val secondLock = SecondLock(session, server, install)
    val quick = QuickSignIn(safeStorage, server, session, install, lock)
    val guide = files.readReportGuide()
    val trail = Trail(guide.limits.leastAccuracyMetres.toDouble())
    val safety = SafetyCheck(storage, settings.values)
    val later = SharedLater(laterSending)
    val sendRules =
        SendRules(app.retrySeconds, guide.limits.oldestDays) {
            settings.values.value.wholeNumber("uploads.part_mb") * MEGABYTE
        }
    val fileSender = FileSender(session, shots, age, app.uploadSeconds)
    val rideBox = RideBox(shelf, session, fileSender, age, network, later.share(), sendRules)
    val dangerReports =
        ReportBox(
            storage = mapStorage,
            session = session,
            sender = fileSender,
            age = age,
            shots = shots,
            network = network,
            preferences = preferences.current,
            later = later.share(),
            rules = sendRules,
        )
    val reports = RideReports(storage, server, answers, app, system, model)
    val passes = PassNotes(storage, settings.values)
    val warnings = WrongWarnings(storage, session, app.retrySeconds, guide.limits.oldestDays)
    val moves = SuddenMoves(storage, session, answers, settings.values, app.retrySeconds, guide.limits.oldestDays)
    val whereabouts = Whereabouts(storage)
    val crashes = CrashWatch(motion, settings.values)
    val rides =
        RideKeeper(
            settings = settings.values,
            map = holeMap.copy,
            storage = storage,
            elapsed = elapsed,
            findMuted = { preferences.current.value.muted },
            readBattery = phone::readBattery,
            onEnd = { counts ->
                moves.finish()
                preferences.current.value.let { reports.add(counts, it.vehicle, it.seat) }
            },
            onFix = {
                trail.take(it)
                shelf.take(it)
                whereabouts.take(it)
                safety.take(it)
                crashes.take(it)
                moves.take(it)
            },
            onStart = {
                safety.finish()
                warnings.begin()
                moves.begin()
                passes.begin()
            },
            onWarning = warnings::note,
            onPass = passes::note,
        )
    val numbers = NumberBook(storage, server, settings.values, app.retrySeconds)
    val contacts = ContactBook(safeStorage, session, app.retrySeconds)
    val alerts =
        AlertBox(
            safeStorage = safeStorage,
            session = session,
            contacts = contacts.all,
            sms = sms,
            write = AlertWords(files, settings.values)::write,
            settings = settings.values,
            later = later.share(),
            retrySeconds = app.retrySeconds,
        )
    val medical = MedicalBook(safeStorage, session)
    val talks = TalkBox(safeStorage, session, later.share(), app.retrySeconds)
    val visits = VisitBook(safeStorage, session, app.retrySeconds)
    val realMessages = RealMessages(safeStorage, session, app.retrySeconds)
    val privacy = files.readPrivacy()
    val replays =
        Replays(session, ownData, settings.values::value, holeMap.copy::value) { preferences.current.value.muted }
    val ownData = OwnData(session, server, install, ownData, privacy.sources)
    val accidents =
        AccidentBook(
            safeStorage,
            session,
            fileSender,
            this.accidents,
            AccidentRules(app.retrySeconds, sendRules.findPartBytes) {
                settings.values.value.wholeNumber("accidents.kept_days")
            },
        )
    val joining =
        RiderBook(
            storage,
            safeStorage,
            session,
            server,
            PaperBox(safeStorage, session, papers, app.uploadSeconds),
            app.retrySeconds,
        )
    val money = MoneyBook(safeStorage, session, this.ownData, files, app.retrySeconds)
    val rights = OwnRights(storage, session, app.retrySeconds)
    val finds = FindBox(safeStorage, session, rights.all, app.retrySeconds)
    val agreements = files.readAgreements()
    val answerSender = AnswerSender(answers, session, app::retrySeconds)

    val languages = files.nameLanguages()
    val findLanguage = { chooseLanguage(languages.keys) }
    val signals =
        Signals(
            voice = voice,
            vibration = vibration,
            settings = settings.values,
            preferences = preferences.current,
            map = holeMap.copy,
            findText = { files.readTexts(findLanguage()).write(it) },
            findLanguage = findLanguage,
        )

    val raise: suspend (AlertSource) -> Unit = { source ->
        if (session.state.value.isSignedIn) {
            val language = findLanguage()
            val texts = files.readTexts(language)
            val place = whereabouts.describe(texts, holeMap.copy.value, settings.values.value)
            alerts.raise(source, place, language)
        }
    }

    val crash =
        CrashQuestion(
            storage = storage,
            crash = crashes.crash,
            clear = crashes::clear,
            settings = settings.values,
            elapsed = elapsed,
            alarm = CrashAlarm({ signals.alarm("app.crash_question") }, signals::rest),
        ) {
            raise(AlertSource.Crash)
        }
    val siren = Siren(voice, settings.values)
    val shake = ShakeWatch(motion, settings.values, preferences.current)
    val shakeQuestion =
        CrashQuestion(
            storage = storage,
            crash = shake.found,
            clear = shake::clear,
            settings = settings.values,
            elapsed = elapsed,
            alarm = CrashAlarm({ signals.alarm("app.shaken_question") }, signals::rest),
            rules = SHAKE_RULES,
        ) {
            if (preferences.current.value.hasSiren) siren.start()
            findNewestPlace(settings.values.value, whereabouts)
            raise(AlertSource.Shake)
        }
    val silentSignal =
        SecretSignal(volumeKeys, settings.values, preferences.current, elapsed) {
            findNewestPlace(settings.values.value, whereabouts)
            raise(AlertSource.Secret)
        }

    val recorder =
        RideRecorder(
            camera = filmCamera,
            motion = motion,
            shelf = shelf,
            rides = rides,
            phone = phone,
            settings = settings.values,
            elapsed = elapsed,
            keepReady = background::keepReady,
            tell = { signals.tellNews(it) },
            findOwner = {
                session.state.value.account
                    ?.id
            },
            onEnd = rideBox::look,
        )

    return Parts(
        app = app,
        waiting = files.readWaitingTimes(),
        design = files.readDesign(),
        symbols = files.readSymbols(),
        languages = languages,
        server = server,
        install = install,
        settings = settings,
        holeMap = holeMap,
        rides = rides,
        agreements = agreements,
        session = session,
        age = age,
        number = OwnNumber(session, server, install),
        steps = OwnSteps(session),
        signUp = SignUp(safeStorage, server, install, session, answers),
        update = update,
        signals = signals,
        watch = RideWatch(rides, locations, settings.values, signals) { crashes.run(rides.now.map { it != null }) },
        guide = guide,
        reports = dangerReports,
        trail = trail,
        warnings = warnings,
        passes = passes,
        collecting =
            Collecting(
                recorder = recorder,
                rights = rights.all,
                answers = answers,
                agreements = agreements,
                settings = settings.values,
                findPlace = rides::lastPlace,
                isLocated = ::isLocated,
            ),
        rights = rights.all,
        numbers = numbers,
        contacts = contacts,
        alerts = alerts,
        talks = talks,
        visits = visits,
        realMessages = realMessages,
        finds = finds,
        secondLock = secondLock,
        quick = quick,
        privacy = privacy,
        ownData = ownData,
        replays = replays,
        accidents = accidents,
        joining = joining,
        money = money,
        crash = crash,
        shake = shake,
        shakeQuestion = shakeQuestion,
        silentSignal = silentSignal,
        medical = medical,
        siren = siren,
        sms = sms,
        whereabouts = whereabouts,
        safety = safety,
        recorder = recorder,
        rideBox = rideBox,
        work =
            SharedWork {
                coroutineScope {
                    launch { settings.keepFresh() }
                    launch { holeMap.keepFresh { rides.lastPlace } }
                    launch { answerSender.keepSent() }
                    launch { reports.keepSent() }
                    launch { dangerReports.keepSent() }
                    launch { rideBox.keepSent() }
                    launch { warnings.keepSent() }
                    launch { moves.keepSent() }
                    launch { rights.keepFresh() }
                    launch { numbers.keepFresh() }
                    launch { contacts.keepFresh() }
                    launch { alerts.keepSent() }
                    launch { talks.keepFresh() }
                    launch { visits.keepFresh() }
                    launch { realMessages.keepFresh() }
                    launch { finds.keepFresh() }
                    launch { accidents.keepClean() }
                    launch { joining.keepRiderFresh() }
                    launch { joining.keepPersonFresh() }
                    launch { joining.keepWorkFresh() }
                    launch { money.keepForOwner() }
                    launch { joining.box.keepClean() }
                    launch { medical.keepClean() }
                    launch { talks.keepSent() }
                    launch { crash.run() }
                    launch { shakeQuestion.run() }
                    launch { silentSignal.run() }
                    launch { siren.run() }
                }
            },
    )
}

private suspend fun Device.findNewestPlace(
    settings: SettingValues,
    whereabouts: Whereabouts,
) {
    if (!isLocated()) return
    withTimeoutOrNull(settings.wholeNumber("emergency.place_seconds").seconds) {
        locations.fixes(settings.number("position.every_seconds").seconds).firstOrNull()?.let(whereabouts::take)
    }
}

fun Device.answer(
    agreement: Agreement,
    accepted: Boolean,
    language: String,
) {
    answers.give(agreement, accepted, language)

    if (accepted && agreement.key == LOCATION && location.state.value == Access.NotAsked) {
        location.ask()
    }
}

fun Device.chooseLanguage(known: Set<String>): String =
    chooseLanguage(listOf(preferences.current.value.language, phoneLanguage()), known.toList())
