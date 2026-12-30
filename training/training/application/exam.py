from collections.abc import Sequence
from typing import Protocol

from training.domain.comparison import Candidate
from training.domain.lessons import Lesson, LessonSet, Side
from training.domain.pictures import Judged
from training.domain.scores import ScoreRules, choose_level, judge


class Examinee(Protocol):
    def find(self, lessons: Sequence[Lesson]) -> tuple[list[Judged], float]: ...


def examine(name: str, examinee: Examinee, lessons: LessonSet, wanted: float, rules: ScoreRules) -> Candidate:
    tuned, _ = examinee.find(lessons.on(Side.TUNING))
    level = choose_level(tuned, wanted, rules)
    judged, seconds = examinee.find(lessons.on(Side.HIDDEN))
    return Candidate(name, lessons.fingerprint, judge(judged, level, rules), seconds)
