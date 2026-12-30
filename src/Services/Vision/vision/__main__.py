import signal
from threading import Event

from vision.application.check_file import CheckFile
from vision.application.cut_pictures import CutPictures
from vision.application.look_through import LookThrough
from vision.imaging.cutting import FrameCutter
from vision.imaging.looking import FilmReader, ModelShelf
from vision.infrastructure.closing import hide_secrets
from vision.infrastructure.health import HealthServer, Pulse
from vision.infrastructure.message_loop import MessageLoop, Work
from vision.infrastructure.sandbox import Sandbox, StoppedError
from vision.infrastructure.settings import Settings, read_version
from vision.infrastructure.storage import S3FileStore
from vision.infrastructure.telemetry import Meters, create_reader, start_logs


def main() -> None:
    hide_secrets()
    start_logs()
    settings = Settings()
    version = read_version()
    stop = Event()

    for name in (signal.SIGTERM, signal.SIGINT):
        signal.signal(name, lambda *_: stop.set())

    def go_on() -> None:
        if stop.is_set():
            raise StoppedError

    pulse = Pulse(settings.health.beat_seconds)
    service = settings.messages.service
    health = HealthServer(settings.health, pulse, {"service": service, "version": version, "source": settings.source})
    meters = Meters(service, version, create_reader(settings.telemetry))
    store, checked_by = S3FileStore(settings.storage), f"{service} {version}"
    check = CheckFile(store, Sandbox(settings.sandbox, settings.imaging, stop), checked_by)
    cut = CutPictures(store, FrameCutter(settings.imaging.cut), checked_by)
    look = LookThrough(
        store,
        FilmReader(settings.imaging.looking),
        ModelShelf(settings.imaging.looking),
        checked_by,
        settings.imaging.looking.most_finds,
        go_on,
    )
    health.start()

    try:
        MessageLoop(settings.messages, Work(check, cut, look), meters, pulse.beat, stop).run()
    finally:
        health.close()
        meters.close()


if __name__ == "__main__":
    main()
