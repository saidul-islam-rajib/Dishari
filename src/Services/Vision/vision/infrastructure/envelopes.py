import json
from collections.abc import Callable
from dataclasses import asdict, dataclass
from datetime import UTC, datetime
from typing import Any
from uuid import UUID, uuid4

from vision.domain.cuts import CutResult, PictureMoment, WantedPictures
from vision.domain.files import CheckedCopy, CheckResult, FileKind, Lock, ReceivedFile, Refusal
from vision.domain.looks import LookingModel, LookResult, WantedLook

FILE_RECEIVED = "Platform.Evidence.Contracts.Events.FileReceived"
PICTURES_WANTED = "Platform.Evidence.Contracts.Events.PicturesWanted"
LOOK_WANTED = "Platform.Evidence.Contracts.Events.LookWanted"
PICTURES_CUT = "Platform.Vision.Contracts.Events.PicturesCut"
FILM_LOOKED = "Platform.Vision.Contracts.Events.FilmLooked"
FILE_CHECKED = "Platform.Vision.Contracts.Events.FileChecked"
FILE_LOCKED = "Platform.Vision.Contracts.Events.FileLocked"
FILE_REFUSED = "Platform.Vision.Contracts.Events.FileRefused"

DECIMALS = 4

type Headers = list[tuple[str, str | bytes | None]]
type Asked = ReceivedFile | WantedPictures | WantedLook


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


def _read_look(content: dict[str, Any]) -> WantedLook:
    model = content["model"]
    red, green, blue = map(float, model["mean"])
    red_step, green_step, blue_step = map(float, model["deviation"])
    return WantedLook(
        UUID(content["uploadId"]),
        LookingModel(
            number=int(model["number"]),
            file_key=str(model["fileKey"]),
            sha256=str(model["sha256"]),
            side=int(model["side"]),
            mean=(red, green, blue),
            deviation=(red_step, green_step, blue_step),
            dangers=tuple(map(str, model["dangers"])),
            lookalikes=tuple(map(str, model["lookalikes"])),
            level=float(model["level"]),
        ),
    )


READERS: dict[str, Callable[[dict[str, Any]], Asked]] = {
    FILE_RECEIVED: _read_file,
    PICTURES_WANTED: _read_wanted,
    LOOK_WANTED: _read_look,
}


def read(headers: Headers | dict[str, str | bytes | None] | None, body: bytes | None) -> Asked | None:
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


def write_look(result: LookResult, source: str) -> Envelope:
    width, height = result.size
    looks = [
        {
            "atMs": look.at_ms,
            "finds": [
                {"type": find.type}
                | {
                    name: round(value, DECIMALS)
                    for name, value in ({"certainty": find.certainty} | asdict(find.spot)).items()
                }
                for find in look.finds
            ],
        }
        for look in result.looks
    ]
    content = {
        "uploadId": str(result.upload_id),
        "model": result.model,
        "lookedBy": result.looked_by,
        "width": width,
        "height": height,
        "looks": looks,
    }
    return _wrap(FILM_LOOKED, result.upload_id, content, source)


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
