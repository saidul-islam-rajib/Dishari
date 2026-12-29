from collections.abc import Iterable, Mapping
from dataclasses import dataclass
from pathlib import Path
from tempfile import TemporaryDirectory
from typing import Protocol
from uuid import UUID

from vision.domain.cuts import CutPicture, CutResult, PictureMoment, WantedPictures
from vision.domain.files import CheckedCopy


class CopyStore(Protocol):
    def fetch_checked(self, key: str, target: Path) -> bool: ...

    def keep_checked(self, key: str, source: Path, content_type: str, checked_by: str) -> CheckedCopy: ...


class Cutter(Protocol):
    content_type: str

    def cut(self, video: Path, folder: Path, moments: Iterable[PictureMoment]) -> Mapping[UUID, Path]: ...


@dataclass(frozen=True, slots=True)
class CutPictures:
    store: CopyStore
    cutter: Cutter
    checked_by: str

    def run(self, wanted: WantedPictures) -> CutResult | None:
        with TemporaryDirectory() as folder:
            video = Path(folder, "video")

            if not self.store.fetch_checked(str(wanted.upload_id), video):
                return None

            cut = self.cutter.cut(video, Path(folder), wanted.pictures)
            return CutResult(
                wanted.upload_id, self.checked_by, tuple(self._keep(name, path) for name, path in cut.items())
            )

    def _keep(self, name: UUID, path: Path) -> CutPicture:
        kept = self.store.keep_checked(str(name), path, self.cutter.content_type, self.checked_by)
        return CutPicture(name, kept.content_type, kept.size)
