from collections.abc import Sequence
from dataclasses import dataclass
from enum import StrEnum

from training.domain.lessons import LessonError
from training.domain.scores import Report


class Reason(StrEnum):
    ONLY_ONE = "only_one"
    HIGHER_SCORE = "higher_score"
    MORE_HOLES = "more_holes"
    FASTER = "faster"
    SAME = "same"


@dataclass(frozen=True)
class Candidate:
    name: str
    set: str
    report: Report
    seconds: float


@dataclass(frozen=True)
class Verdict:
    winner: Candidate
    reason: Reason
    sure: bool


def compare(candidates: Sequence[Candidate]) -> Verdict:
    if len({candidate.set for candidate in candidates}) != 1:
        raise LessonError("Only models that were scored with the same set can be compared.")

    if len({tuple(candidate.report.conditions) for candidate in candidates}) != 1:
        raise LessonError("Only models that were scored in the same conditions can be compared.")

    first, *others = sorted(candidates, key=_rank, reverse=True)

    if not others:
        return Verdict(first, Reason.ONLY_ONE, sure=False)

    pairs = zip((Reason.HIGHER_SCORE, Reason.MORE_HOLES, Reason.FASTER), _rank(first), _rank(others[0]), strict=True)
    reason = next((reason for reason, best, second in pairs if best > second), Reason.SAME)
    return Verdict(first, reason, sure=_lowest(first) > _highest(others[0]))


def _rank(candidate: Candidate) -> tuple[float, float, float]:
    total, found = candidate.report.total, candidate.report.all.found
    return total.value if total else 0, found.value if found else 0, -candidate.seconds


def _lowest(candidate: Candidate) -> float:
    return candidate.report.total.lowest if candidate.report.total else 0


def _highest(candidate: Candidate) -> float:
    return candidate.report.total.highest if candidate.report.total else 0
