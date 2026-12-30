from collections.abc import Callable, Iterator
from dataclasses import dataclass
from pathlib import Path
from tempfile import TemporaryDirectory
from typing import Protocol

from vision.domain.looks import Find, Look, LookingModel, LookResult, WantedLook, keep_surest


class FilmStore(Protocol):
    def fetch_checked(self, key: str, target: Path) -> bool: ...

    def fetch_model(self, key: str, target: Path) -> bool: ...


class Reader[T](Protocol):
    def measure(self, film: Path) -> tuple[int, int]: ...

    def read(self, film: Path) -> Iterator[tuple[int, T]]: ...


class Finder[T](Protocol):
    def find(self, picture: T) -> tuple[Find, ...]: ...


class Shelf[T](Protocol):
    def take(self, model: LookingModel, fetch: Callable[[Path], bool]) -> Finder[T]: ...


@dataclass(frozen=True, slots=True)
class LookThrough[T]:
    store: FilmStore
    reader: Reader[T]
    shelf: Shelf[T]
    looked_by: str
    most_finds: int
    go_on: Callable[[], None]

    def run(self, wanted: WantedLook) -> LookResult | None:
        with TemporaryDirectory() as folder:
            film = Path(folder, "film")

            if not self.store.fetch_checked(str(wanted.upload_id), film):
                return None

            model = wanted.model
            finder = self.shelf.take(model, lambda target: self.store.fetch_model(model.file_key, target))
            looks = keep_surest(self._look(finder, film), self.most_finds)
            return LookResult(wanted.upload_id, model.number, self.looked_by, self.reader.measure(film), looks)

    def _look(self, finder: Finder[T], film: Path) -> Iterator[Look]:
        for at_ms, picture in self.reader.read(film):
            self.go_on()
            yield Look(at_ms, finder.find(picture))
