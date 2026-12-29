from dataclasses import dataclass
from uuid import UUID


@dataclass(frozen=True, slots=True)
class PictureMoment:
    id: UUID
    at_ms: int


@dataclass(frozen=True, slots=True)
class WantedPictures:
    upload_id: UUID
    pictures: tuple[PictureMoment, ...]


@dataclass(frozen=True, slots=True)
class CutPicture:
    id: UUID
    content_type: str
    size: int


@dataclass(frozen=True, slots=True)
class CutResult:
    upload_id: UUID
    checked_by: str
    pictures: tuple[CutPicture, ...]
