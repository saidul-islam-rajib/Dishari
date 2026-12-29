import json
from collections.abc import Callable
from dataclasses import dataclass
from datetime import UTC, datetime
from typing import Any
from uuid import UUID, uuid4

from vision.domain.cuts import CutResult, PictureMoment, WantedPictures
from vision.domain.files import CheckedCopy, CheckResult, FileKind, Lock, ReceivedFile, Refusal

FILE_RECEIVED = "Platform.Evidence.Contracts.Events.FileReceived"
PICTURES_WANTED = "Platform.Evidence.Contracts.Events.PicturesWanted"
PICTURES_CUT = "Platform.Vision.Contracts.Events.PicturesCut"
FILE_CHECKED = "Platform.Vision.Contracts.Events.FileChecked"
FILE_LOCKED = "Platform.Vision.Contracts.Events.FileLocked"
FILE_REFUSED = "Platform.Vision.Contracts.Events.FileRefused"

type Headers = list[tuple[str, str | bytes | None]]


class UnreadableMessageError(Exception):
    pass


@dataclass(frozen=True, slots=True)
class Envelope:
    key: str
    body: bytes
    headers: Headers


def _read_file(content: dict[str, Any]) -> ReceivedFile:
    return ReceivedFile(UUID(content["uploadId"]), FileKind(content["kind"]), str(content["contentType"]))


def _read_wanted(content: dict[str, Any]) -> WantedPictures:
    pictures = tuple(PictureMoment(UUID(picture["id"]), int(picture["atMs"])) for picture in content["pictures"])
    return WantedPictures(UUID(content["uploadId"]), pictures)


READERS: dict[str, Callable[[dict[str, Any]], ReceivedFile | WantedPictures]] = {
    FILE_RECEIVED: _read_file,
    PICTURES_WANTED: _read_wanted,
}


def read(
    headers: Headers | dict[str, str | bytes | None] | None, body: bytes | None
) -> ReceivedFile | WantedPictures | None:
    name = dict(headers or []).get("message-type")
    name = name.decode(errors="replace") if isinstance(name, bytes) else name

    if name not in READERS:
        return None

    try:
        return READERS[name](json.loads(body or b""))
    except (ValueError, KeyError, TypeError) as error:
        raise UnreadableMessageError from error


def write_cut(result: CutResult, source: str) -> Envelope:
    pictures = [
        {"id": str(picture.id), "contentType": picture.content_type, "bytes": picture.size}
        for picture in result.pictures
    ]
    content = {"uploadId": str(result.upload_id), "checkedBy": result.checked_by, "pictures": pictures}
    return _wrap(PICTURES_CUT, result.upload_id, content, source)


def write(result: CheckResult, source: str) -> Envelope:
    outcome = result.outcome
    content: dict[str, object] = {"uploadId": str(result.upload_id), "checkedBy": result.checked_by}

    match outcome:
        case CheckedCopy():
            name = FILE_CHECKED
            content |= {"contentType": outcome.content_type, "bytes": outcome.size}
        case Lock():
            name = FILE_LOCKED
            content |= {"score": outcome.score}
        case Refusal():
            name = FILE_REFUSED
            content |= {"reason": outcome.value}

    return _wrap(name, result.upload_id, content, source)


def _wrap(name: str, upload_id: UUID, content: dict[str, Any], source: str) -> Envelope:
    headers = {
        "id": str(uuid4()),
        "message-type": name,
        "content-type": "application/json",
        "source": source,
        "sent-at": datetime.now(UTC).strftime("%Y-%m-%d %H:%M:%S:%f Z"),
    }
    return Envelope(
        str(upload_id), json.dumps(content).encode(), [(key, value.encode()) for key, value in headers.items()]
    )
