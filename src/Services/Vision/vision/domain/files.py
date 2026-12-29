from dataclasses import dataclass
from enum import StrEnum
from uuid import UUID


class FileKind(StrEnum):
    PICTURE = "Picture"
    VIDEO = "Video"


class Refusal(StrEnum):
    UNREADABLE = "uploads.unreadable"
    WRONG_DIMENSIONS = "uploads.wrong_dimensions"


@dataclass(frozen=True, slots=True)
class ReceivedFile:
    upload_id: UUID
    kind: FileKind
    content_type: str


@dataclass(frozen=True, slots=True)
class CheckedCopy:
    content_type: str
    size: int


@dataclass(frozen=True, slots=True)
class Lock:
    score: float


@dataclass(frozen=True, slots=True)
class CheckResult:
    upload_id: UUID
    checked_by: str
    outcome: CheckedCopy | Refusal | Lock
