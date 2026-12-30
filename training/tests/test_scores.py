from dataclasses import replace
from itertools import pairwise

import pytest

from training.domain.pictures import Box, Find, Judged, Truth
from training.domain.scores import ScoreRules, choose_level, judge
from training.domain.shares import share_of

RULES = ScoreRules(
    dangers=("pothole", "water"),
    lookalikes=("shadow", "oil"),
    shared=0.5,
    spread=1.96,
    tail=0.025,
    fewest_holes=3,
    draws=200,
    seed=7,
)
HOLE = Box("pothole", 0.2, 0.5, 0.2, 0.1)
OTHER = Box("pothole", 0.7, 0.5, 0.2, 0.1)
SHADOW = Box("shadow", 0.7, 0.5, 0.2, 0.1)


def picture(
    boxes: tuple[Box, ...] = (),
    finds: tuple[tuple[Box, float], ...] = (),
    light: str = "day",
    hindrances: tuple[str, ...] = (),
) -> Judged:
    return Judged(Truth(boxes, light, "dry", hindrances), tuple(Find(box, certainty) for box, certainty in finds))


def test_boxes_share_what_both_cover() -> None:
    assert HOLE.shared_with(HOLE) == pytest.approx(1)
    assert HOLE.shared_with(OTHER) == 0
    assert HOLE.shared_with(replace(HOLE, left=0.3)) == pytest.approx(1 / 3)
    assert replace(HOLE, width=0).shared_with(replace(HOLE, width=0)) == 0


def test_a_perfect_model_scores_everything() -> None:
    report = judge([picture((HOLE, OTHER), ((HOLE, 0.9), (OTHER, 0.8)))] * 5, 0.5, RULES)
    assert report.total is not None
    assert (report.total.value, report.total.lowest, report.total.highest) == (1, 1, 1)
    assert report.all.found is not None
    assert report.all.right is not None
    assert (report.all.found.value, report.all.right.value) == (1, 1)
    assert report.all.found.lowest < 1
    assert report.all.enough


def test_two_finds_on_one_hole_count_once_and_the_second_is_wrong() -> None:
    score = judge([picture((HOLE,), ((HOLE, 0.9), (HOLE, 0.8)))], 0.5, RULES).all
    assert score.found is not None
    assert score.right is not None
    assert (score.found.right, score.found.total) == (1, 1)
    assert (score.right.right, score.right.total) == (1, 2)
    assert not score.enough


def test_without_holes_or_finds_there_is_no_share() -> None:
    empty = judge([picture()], 0.5, RULES)
    assert (empty.total, empty.all.found, empty.all.right) == (None, None, None)

    silent = judge([picture((HOLE,))], 0.5, RULES)
    assert silent.total is not None
    assert silent.total.value == 0
    assert silent.all.right is None
    assert silent.all.found is not None
    assert silent.all.found.value == 0

    nothing = judge([], 0.5, RULES)
    assert (nothing.total, nothing.conditions, nothing.all.pictures) == (None, {}, 0)


def test_a_false_warning_names_the_lookalike_it_fell_for() -> None:
    wrong = Box("pothole", 0.7, 0.5, 0.2, 0.1)
    far = Box("pothole", 0.1, 0.1, 0.1, 0.1)
    report = judge([picture((HOLE, SHADOW), ((HOLE, 0.9), (wrong, 0.8), (far, 0.8), (SHADOW, 0.9)))], 0.5, RULES)
    assert report.mistaken == {"shadow": 1, "oil": 0}
    assert report.all.right is not None
    assert (report.all.right.right, report.all.right.total) == (1, 3)
    assert judge([picture((SHADOW,), ((wrong, 0.4),))], 0.5, RULES).mistaken["shadow"] == 0


def test_another_danger_still_warns_but_its_type_is_wrong() -> None:
    report = judge([picture((HOLE,), ((replace(HOLE, type="water"), 0.9),))], 0.5, RULES)
    assert report.all.found is not None
    assert report.all.found.value == 1
    assert report.types["pothole"].found is not None
    assert report.types["pothole"].found.value == 0
    assert report.types["water"].right is not None
    assert report.types["water"].right.value == 0


def test_each_condition_is_scored_alone() -> None:
    pictures = [
        picture((HOLE,), ((HOLE, 0.9),)),
        picture((HOLE,), light="night"),
        picture((HOLE,), ((HOLE, 0.9),), light="night", hindrances=("glare",)),
    ]
    conditions = judge(pictures, 0.5, RULES).conditions
    assert list(conditions) == ["hindrance.glare", "light.day", "light.night", "weather.dry"]
    found = {name: score.found.value for name, score in conditions.items() if score.found}
    assert found == {"hindrance.glare": 1, "light.day": 1, "light.night": 0.5, "weather.dry": pytest.approx(2 / 3)}


def test_the_same_finds_always_give_the_same_report() -> None:
    pictures = [
        picture((HOLE, OTHER), ((HOLE, 0.9), (SHADOW, 0.3))),
        picture((HOLE,)),
        picture((), ((OTHER, 0.95),)),
    ] * 4
    first = judge(pictures, 0.5, RULES)
    assert first == judge(pictures, 0.5, RULES)
    assert first.total is not None
    assert first.total.lowest <= first.total.value <= first.total.highest
    assert first.total.lowest < first.total.highest


def test_the_average_falls_when_a_wrong_find_is_surer_than_a_right_one() -> None:
    right_first = judge([picture((HOLE,), ((HOLE, 0.9), (OTHER, 0.5)))], 0.5, RULES).total
    wrong_first = judge([picture((HOLE,), ((HOLE, 0.5), (OTHER, 0.9)))], 0.5, RULES).total
    assert right_first is not None
    assert wrong_first is not None
    assert (right_first.value, wrong_first.value) == (1, 0.5)


def test_the_level_is_the_lowest_that_is_right_often_enough() -> None:
    pictures = [
        picture((HOLE,), ((HOLE, 0.9),)),
        picture((HOLE,), ((HOLE, 0.7), (OTHER, 0.6))),
        picture((HOLE,), ((HOLE, 0.5),)),
        picture((), ((HOLE, 0.2), (OTHER, 0.1))),
    ]
    assert choose_level(pictures, 1, RULES) == 0.7
    assert choose_level(pictures, 0.75, RULES) == 0.5
    assert choose_level(pictures, 0.1, RULES) == 0.1


def test_equal_certainties_are_taken_together() -> None:
    assert choose_level([picture((HOLE,), ((HOLE, 0.8), (OTHER, 0.8)))], 1, RULES) == 0.8
    assert choose_level([picture((HOLE,), ((OTHER, 0.9), (HOLE, 0.6)))], 1, RULES) == 0.6


def test_without_any_right_find_the_level_lets_nothing_through() -> None:
    assert choose_level([], 0.9, RULES) == 1
    assert choose_level([picture((HOLE,), ((OTHER, 0.9),))], 0.9, RULES) == 1


def test_a_share_has_a_margin_that_shrinks_with_more_examples() -> None:
    assert share_of(0, 0, 1.96) is None
    widths = []

    for total in (10, 100, 1000):
        share = share_of(total * 9 // 10, total, 1.96)
        assert share is not None
        assert 0 <= share.lowest < 0.9 < share.highest <= 1
        widths.append(share.highest - share.lowest)

    assert all(wide > narrow for wide, narrow in pairwise(widths))
    known = share_of(9, 10, 1.96)
    assert known is not None
    assert known.lowest == pytest.approx(0.5958, abs=1e-3)
    assert known.highest == pytest.approx(0.9821, abs=1e-3)
    none = share_of(0, 5, 1.96)
    assert none is not None
    assert none.lowest == 0
