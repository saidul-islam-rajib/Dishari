from pathlib import Path
from typing import Protocol

from vision.imaging.pixels import Box, Pixels

MODELS = Path(__file__).parents[1] / "models"


class MissingModelError(Exception):
    pass


class Finder(Protocol):
    @property
    def every(self) -> int: ...

    def find(self, pixels: Pixels) -> list[Box]: ...


def find_model(name: str) -> Path:
    path = MODELS / name

    if not path.is_file():
        raise MissingModelError(f"The model {name} is missing")

    return path
