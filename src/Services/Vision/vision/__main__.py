import signal
from threading import Event

from vision.application.check_file import CheckFile
from vision.infrastructure.health import HealthServer, Pulse
from vision.infrastructure.message_loop import MessageLoop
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
    check = CheckFile(
        S3FileStore(settings.storage), Sandbox(settings.sandbox, settings.imaging, stop), f"{service} {version}"
    )
    health.start()

    try:
        MessageLoop(settings.messages, check, meters, pulse.beat, stop).run()
    finally:
        health.close()
        meters.close()


if __name__ == "__main__":
    main()
