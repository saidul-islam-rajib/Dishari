import signal
from threading import Event

from vision.application.check_file import CheckFile
from vision.application.cut_pictures import CutPictures
from vision.imaging.cutting import FrameCutter
from vision.infrastructure.health import HealthServer, Pulse
from vision.infrastructure.message_loop import MessageLoop, Work
from vision.infrastructure.sandbox import Sandbox
from vision.infrastructure.settings import Settings, read_version
from vision.infrastructure.storage import S3FileStore
from vision.infrastructure.telemetry import Meters, create_reader, start_logs


def main() -> None:
    start_logs()
    settings = Settings()
    version = read_version()
    stop = Event()

    for name in (signal.SIGTERM, signal.SIGINT):
        signal.signal(name, lambda *_: stop.set())

    pulse = Pulse(settings.health.beat_seconds)
    service = settings.messages.service
    health = HealthServer(settings.health, pulse, {"service": service, "version": version, "source": settings.source})
    meters = Meters(service, version, create_reader(settings.telemetry))
    store, checked_by = S3FileStore(settings.storage), f"{service} {version}"
    check = CheckFile(store, Sandbox(settings.sandbox, settings.imaging, stop), checked_by)
    cut = CutPictures(store, FrameCutter(settings.imaging.cut), checked_by)
    health.start()

    try:
        MessageLoop(settings.messages, Work(check, cut), meters, pulse.beat, stop).run()
    finally:
        health.close()
        meters.close()


if __name__ == "__main__":
    main()
