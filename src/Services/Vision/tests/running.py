import json
import time
from collections.abc import Callable, Iterator
from contextlib import contextmanager
from threading import Event, Thread
from uuid import UUID, uuid4

import boto3
from confluent_kafka import Consumer, Message, Producer

from tests.containers import Storage
from vision.application.check_file import Checker, CheckFile
from vision.application.cut_pictures import CutPictures
from vision.application.look_through import LookThrough
from vision.imaging.cutting import FrameCutter
from vision.imaging.looking import FilmReader, ModelShelf
from vision.infrastructure.envelopes import FILE_RECEIVED
from vision.infrastructure.message_loop import MessageLoop, Work
from vision.infrastructure.settings import Settings
from vision.infrastructure.storage import S3FileStore
from vision.infrastructure.telemetry import Meters

CHECKED_BY = "vision test"


def eventually(check: Callable[[], bool], seconds: float = 30) -> bool:
    end = time.monotonic() + seconds

    while time.monotonic() < end:
        if check():
            return True
        time.sleep(0.05)

    return False


@contextmanager
def running(
    settings: Settings, checker: Checker, stop: Event, go_on: Callable[[], None] | None = None
) -> Iterator[Thread]:
    check = CheckFile(S3FileStore(settings.storage), checker, CHECKED_BY)
    cut = CutPictures(S3FileStore(settings.storage), FrameCutter(settings.imaging.cut), CHECKED_BY)
    look = LookThrough(
        S3FileStore(settings.storage),
        FilmReader(settings.imaging.looking),
        ModelShelf(settings.imaging.looking),
        CHECKED_BY,
        settings.imaging.looking.most_finds,
        go_on or (lambda: None),
    )
    loop = MessageLoop(settings.messages, Work(check, cut, look), Meters("vision", "test", None), lambda: None, stop)
    thread = Thread(target=loop.run)
    thread.start()

    try:
        yield thread
    finally:
        stop.set()
        thread.join(30)


class Evidence:
    def __init__(self, settings: Settings, storage: Storage) -> None:
        self._settings = settings
        self.files = boto3.client(
            "s3",
            endpoint_url=storage.address,
            region_name="local",
            aws_access_key_id="evidence",
            aws_secret_access_key=storage.evidence_key,
        )
        address: dict[str, str | int | float | bool] = {"bootstrap.servers": settings.messages.address}
        self._producer = Producer(address)
        self._consumer = Consumer(
            address | {"group.id": str(uuid4()), "auto.offset.reset": "earliest", "allow.auto.create.topics": True}
        )
        self._consumer.subscribe([settings.messages.send_to])

    def upload(self, content: bytes, content_type: str = "image/jpeg", kind: str = "Picture") -> UUID:
        upload = uuid4()
        self.files.put_object(Bucket="incoming", Key=str(upload), Body=content, ContentType=content_type)
        self.announce(upload, content_type, kind)
        return upload

    def announce(self, upload: UUID, content_type: str = "image/jpeg", kind: str = "Picture") -> None:
        self.send(json.dumps({"uploadId": str(upload), "kind": kind, "contentType": content_type}).encode())

    def send(self, body: bytes, name: str = FILE_RECEIVED) -> None:
        self._producer.produce(self._settings.messages.listen_to, body, "one", headers={"message-type": name})
        self._producer.flush()

    def read_checked(self, upload: UUID) -> bytes:
        return self.files.get_object(Bucket="checked", Key=str(upload))["Body"].read()

    def receive(self, seconds: float = 30) -> Message:
        end = time.monotonic() + seconds

        while time.monotonic() < end:
            message = self._consumer.poll(0.2)
            if message is not None and message.error() is None:
                return message

        raise TimeoutError

    def receive_content(self) -> dict[str, object]:
        content: dict[str, object] = json.loads(self.receive().value() or b"")
        return content
