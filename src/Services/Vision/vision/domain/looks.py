from collections.abc import Iterable
from dataclasses import dataclass
from uuid import UUID

type Colours = tuple[float, float, float]


class DamagedModelError(Exception):
    pass


@dataclass(frozen=True, slots=True)
class LookingModel:
    number: int
    file_key: str
    sha256: str
    side: int
    mean: Colours
    deviation: Colours
    dangers: tuple[str, ...]
    lookalikes: tuple[str, ...]
    level: float


@dataclass(frozen=True, slots=True)
class WantedLook:
    upload_id: UUID
    model: LookingModel


@dataclass(frozen=True, slots=True)
class Spot:
    left: float
    top: float
    width: float
    height: float


@dataclass(frozen=True, slots=True)
class Find:
    type: str
    certainty: float
    spot: Spot


@dataclass(frozen=True, slots=True)
class Look:
    at_ms: int
    finds: tuple[Find, ...]


@dataclass(frozen=True, slots=True)
class LookResult:
    upload_id: UUID
    model: int
    looked_by: str
    size: tuple[int, int]
    looks: tuple[Look, ...]


def keep_surest(looks: Iterable[Look], most: int) -> tuple[Look, ...]:
    seen = [(look.at_ms, find) for look in looks for find in look.finds]
    surest = sorted(seen, key=lambda pair: pair[1].certainty, reverse=True)[:most]
    kept: dict[int, list[Find]] = {}

    for at_ms, find in sorted(surest, key=lambda pair: pair[0]):
        kept.setdefault(at_ms, []).append(find)

    return tuple(Look(at_ms, tuple(finds)) for at_ms, finds in kept.items())
