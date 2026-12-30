from dataclasses import dataclass
from typing import Self


@dataclass(frozen=True)
class Box:
    type: str
    left: float
    top: float
    width: float
    height: float

    def shared_with(self, other: Self) -> float:
        width = min(self.left + self.width, other.left + other.width) - max(self.left, other.left)
        height = min(self.top + self.height, other.top + other.height) - max(self.top, other.top)
        shared = max(width, 0) * max(height, 0)
        together = self.width * self.height + other.width * other.height - shared
        return shared / together if together > 0 else 0


@dataclass(frozen=True)
class Find:
    box: Box
    certainty: float


@dataclass(frozen=True)
class Truth:
    boxes: tuple[Box, ...]
    light: str
    weather: str
    hindrances: tuple[str, ...] = ()

    @property
    def conditions(self) -> tuple[str, ...]:
        return (f"light.{self.light}", f"weather.{self.weather}", *(f"hindrance.{name}" for name in self.hindrances))


@dataclass(frozen=True)
class Judged:
    truth: Truth
    finds: tuple[Find, ...]
