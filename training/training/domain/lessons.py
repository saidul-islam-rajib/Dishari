from collections.abc import Sequence
from dataclasses import dataclass
from enum import StrEnum
from pathlib import Path

from training.domain.pictures import Truth


class Side(StrEnum):
    LEARNING = "learning"
    TUNING = "tuning"
    HIDDEN = "hidden"


class LessonError(Exception):
    pass


@dataclass(frozen=True)
class Lesson:
    file: Path
    side: Side
    truth: Truth


@dataclass(frozen=True)
class LessonSet:
    number: int
    fingerprint: str
    dangers: tuple[str, ...]
    lookalikes: tuple[str, ...]
    lessons: tuple[Lesson, ...]
    broken: tuple[str, ...]

    @property
    def types(self) -> tuple[str, ...]:
        return (*self.dangers, *self.lookalikes)

    @property
    def missing(self) -> tuple[str, ...]:
        known = {box.type for lesson in self.on(Side.LEARNING) for box in lesson.truth.boxes}
        return tuple(name for name in self.types if name not in known)

    def on(self, side: Side) -> Sequence[Lesson]:
        return [lesson for lesson in self.lessons if lesson.side is side]

    def check(self) -> None:
        for side in Side:
            if not any(box.type in self.dangers for lesson in self.on(side) for box in lesson.truth.boxes):
                raise LessonError(f"The {side} roads have no picture with a danger.")
