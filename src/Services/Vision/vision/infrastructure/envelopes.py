import json
from dataclasses import dataclass
from datetime import UTC, datetime
from uuid import UUID, uuid4

from vision.domain.files import CheckedCopy, CheckResult, FileKind, Lock, ReceivedFile, Refusal

FILE_RECEIVED = "Platform.Evidence.Contracts.Events.FileReceived"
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


def read(headers: Headers | dict[str, str | bytes | None] | None, body: bytes | None) -> ReceivedFile | None:
    if dict(headers or []).get("message-type") not in (FILE_RECEIVED, FILE_RECEIVED.encode()):
        return None

    try:
        content = json.loads(body or b"")
        return ReceivedFile(UUID(content["uploadId"]), FileKind(content["kind"]), str(content["contentType"]))
    except (ValueError, KeyError, TypeError) as error:
        raise UnreadableMessageError from error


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

    headers = {
        "id": str(uuid4()),
        "message-type": name,
        "content-type": "application/json",
        "source": source,
        "sent-at": datetime.now(UTC).strftime("%Y-%m-%d %H:%M:%S:%f Z"),
    }
    return Envelope(
        str(result.upload_id), json.dumps(content).encode(), [(key, value.encode()) for key, value in headers.items()]
    )
