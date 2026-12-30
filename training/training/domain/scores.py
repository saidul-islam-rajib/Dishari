from collections.abc import Callable, Iterable, Sequence
from dataclasses import dataclass

import numpy as np

from training.domain.pictures import Box, Judged
from training.domain.shares import Share, share_of


@dataclass(frozen=True)
class ScoreRules:
    dangers: tuple[str, ...]
    lookalikes: tuple[str, ...]
    shared: float
    spread: float
    tail: float
    fewest_holes: int
    draws: int
    seed: int


@dataclass(frozen=True)
class Average:
    value: float
    lowest: float
    highest: float


@dataclass(frozen=True)
class Score:
    pictures: int
    found: Share | None
    right: Share | None
    enough: bool


@dataclass(frozen=True)
class Report:
    level: float
    total: Average | None
    all: Score
    types: dict[str, Score]
    conditions: dict[str, Score]
    mistaken: dict[str, int]


@dataclass(frozen=True)
class _Outcome:
    certainty: float
    right: bool
    box: Box


type _Fits = Callable[[Box], bool]


def judge(pictures: Sequence[Judged], level: float, rules: ScoreRules) -> Report:
    conditions = sorted({name for picture in pictures for name in picture.truth.conditions})
    return Report(
        level=level,
        total=_average(pictures, rules),
        all=_score(pictures, level, rules, _any_of(rules.dangers)),
        types={name: _score(pictures, level, rules, _any_of((name,))) for name in rules.dangers},
        conditions={
            name: _score(
                [picture for picture in pictures if name in picture.truth.conditions],
                level,
                rules,
                _any_of(rules.dangers),
            )
            for name in conditions
        },
        mistaken=_mistaken(pictures, level, rules),
    )


def choose_level(pictures: Sequence[Judged], wanted: float, rules: ScoreRules) -> float:
    outcomes = sorted(
        (outcome for picture in pictures for outcome in _match(picture, rules, _any_of(rules.dangers))),
        key=lambda outcome: -outcome.certainty,
    )
    holes = _count(pictures, _any_of(rules.dangers))
    chosen: float | None = None
    best = (0.0, 1.0)
    right = 0

    for number, outcome in enumerate(outcomes, start=1):
        right += outcome.right

        if number < len(outcomes) and outcomes[number].certainty == outcome.certainty:
            continue

        if right / number >= wanted:
            chosen = outcome.certainty

        best = max(best, (2 * right / (number + holes), outcome.certainty))

    return best[1] if chosen is None else chosen


def _any_of(names: Sequence[str]) -> _Fits:
    return lambda box: box.type in names


def _count(pictures: Iterable[Judged], fits: _Fits) -> int:
    return sum(fits(box) for picture in pictures for box in picture.truth.boxes)


def _match(picture: Judged, rules: ScoreRules, fits: _Fits) -> list[_Outcome]:
    free = [box for box in picture.truth.boxes if fits(box)]
    outcomes = []

    for find in sorted((find for find in picture.finds if fits(find.box)), key=lambda find: -find.certainty):
        nearest = max(free, key=find.box.shared_with, default=None)
        right = nearest is not None and find.box.shared_with(nearest) >= rules.shared

        if right and nearest is not None:
            free.remove(nearest)

        outcomes.append(_Outcome(find.certainty, right, find.box))

    return outcomes


def _score(pictures: Sequence[Judged], level: float, rules: ScoreRules, fits: _Fits) -> Score:
    outcomes = [
        outcome for picture in pictures for outcome in _match(picture, rules, fits) if outcome.certainty >= level
    ]
    right = sum(outcome.right for outcome in outcomes)
    holes = _count(pictures, fits)
    return Score(
        pictures=len(pictures),
        found=share_of(right, holes, rules.spread),
        right=share_of(right, len(outcomes), rules.spread),
        enough=holes >= rules.fewest_holes,
    )


def _mistaken(pictures: Sequence[Judged], level: float, rules: ScoreRules) -> dict[str, int]:
    counts = dict.fromkeys(rules.lookalikes, 0)

    for picture in pictures:
        likes = [box for box in picture.truth.boxes if box.type in counts]

        for outcome in _match(picture, rules, _any_of(rules.dangers)):
            nearest = max(likes, key=outcome.box.shared_with, default=None)

            if nearest and not outcome.right and outcome.certainty >= level and outcome.box.shared_with(nearest) > 0:
                counts[nearest.type] += 1

    return counts


def _average(pictures: Sequence[Judged], rules: ScoreRules) -> Average | None:
    types = [name for name in rules.dangers if _count(pictures, _any_of((name,)))]

    if not types:
        return None

    parts = [_PrecisionParts(pictures, rules, name) for name in types]
    whole = np.ones(len(pictures), dtype=np.int64)
    chance = np.random.default_rng(rules.seed)
    drawn = [
        _mean([part.average(times) for part in parts])
        for times in (_draw(len(pictures), chance) for _ in range(rules.draws))
    ]
    value = _mean([part.average(whole) for part in parts]) or 0.0
    kept = [number for number in drawn if number is not None] or [value]
    return Average(value, float(np.quantile(kept, rules.tail)), float(np.quantile(kept, 1 - rules.tail)))


def _draw(pictures: int, chance: np.random.Generator) -> np.ndarray:
    return np.bincount(chance.integers(0, pictures, pictures), minlength=pictures)


def _mean(values: Sequence[float | None]) -> float | None:
    known = [value for value in values if value is not None]
    return float(np.mean(known)) if known else None


class _PrecisionParts:
    def __init__(self, pictures: Sequence[Judged], rules: ScoreRules, name: str) -> None:
        fits = _any_of((name,))
        found = sorted(
            ((number, outcome) for number, picture in enumerate(pictures) for outcome in _match(picture, rules, fits)),
            key=lambda pair: (-pair[1].certainty, pair[1].right),
        )
        self._picture = np.array([number for number, _ in found], dtype=np.int64)
        self._right = np.array([outcome.right for _, outcome in found], dtype=np.int64)
        self._holes = np.array([_count([picture], fits) for picture in pictures], dtype=np.int64)

    def average(self, times: np.ndarray) -> float | None:
        holes = int((self._holes * times).sum())

        if holes == 0:
            return None

        weight = times[self._picture]
        right = np.cumsum(self._right * weight)
        warnings = np.cumsum(weight)
        precision = np.divide(right, warnings, out=np.zeros(len(right)), where=warnings > 0)
        best_from_here = np.maximum.accumulate(precision[::-1])[::-1]
        return float((best_from_here * self._right * weight).sum() / holes)
