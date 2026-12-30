from dataclasses import dataclass
from math import sqrt


@dataclass(frozen=True)
class Share:
    right: int
    total: int
    value: float
    lowest: float
    highest: float


def share_of(right: int, total: int, spread: float) -> Share | None:
    if total == 0:
        return None

    value = right / total
    weight = spread**2 / total
    middle = (value + weight / 2) / (1 + weight)
    margin = spread / (1 + weight) * sqrt(value * (1 - value) / total + weight / (4 * total))
    return Share(right, total, value, max(0.0, middle - margin), min(1.0, middle + margin))
