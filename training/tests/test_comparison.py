from dataclasses import replace

import pytest

from training.domain.comparison import Candidate, Reason, compare
from training.domain.lessons import LessonError
from training.domain.scores import Average, Report, Score
from training.domain.shares import share_of
from training.infrastructure.package import to_table


def candidate(name: str, total: float | None, found: int = 5, seconds: float = 0.1, set_name: str = "a") -> Candidate:
    score = Score(10, share_of(found, 10, 1.96), share_of(9, 10, 1.96), enough=True)
    average = None if total is None else Average(total, total - 0.05, total + 0.05)
    return Candidate(name, set_name, Report(0.5, average, score, {}, {"light.day": score}, {}), seconds)


@pytest.mark.parametrize(
    ("first", "second", "reason", "sure"),
    [
        (candidate("a", 0.9), candidate("b", 0.7, 9, 0.01), Reason.HIGHER_SCORE, True),
        (candidate("a", 0.9), candidate("b", 0.85), Reason.HIGHER_SCORE, False),
        (candidate("a", 0.9, 6), candidate("b", 0.9, 5, 0.01), Reason.MORE_HOLES, False),
        (candidate("a", 0.9, seconds=0.1), candidate("b", 0.9, seconds=0.2), Reason.FASTER, False),
        (candidate("a", 0.9), candidate("b", 0.9), Reason.SAME, False),
        (candidate("a", 0.1), candidate("b", None), Reason.HIGHER_SCORE, True),
    ],
)
def test_the_winner_has_a_reason(first: Candidate, second: Candidate, reason: Reason, *, sure: bool) -> None:
    for pair in ([first, second], [second, first]):
        verdict = compare(pair)
        assert (verdict.reason, verdict.sure) == (reason, sure)

        if reason is not Reason.SAME:
            assert verdict.winner is first


def test_one_model_wins_alone_without_being_sure() -> None:
    verdict = compare([candidate("a", 0.9)])
    assert (verdict.reason, verdict.sure) == (Reason.ONLY_ONE, False)


def test_scores_of_another_set_or_other_conditions_are_not_compared() -> None:
    first, second = candidate("a", 0.9), candidate("b", 0.9)

    with pytest.raises(LessonError, match="same set"):
        compare([first, replace(second, set="b")])

    with pytest.raises(LessonError, match="same conditions"):
        compare([first, replace(second, report=replace(second.report, conditions={}))])


def test_the_table_names_the_winner_and_the_reason() -> None:
    first, second = candidate("a", 0.9), candidate("b", None, 0)
    lines = to_table(compare([first, second]), {"a": first, "b": second}).splitlines()
    assert lines[0].startswith("| model | total |")
    assert "light.day" in lines[0]
    assert lines[2] == "| a | 0.900 | 0.850 | 0.950 | 50.0% | 90.0% | 50.0% | 0.100 | higher_score |"
    assert lines[3] == "| b |  |  |  | 0.0% | 90.0% | 0.0% | 0.100 |  |"
