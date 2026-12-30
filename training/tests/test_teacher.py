from collections.abc import Sequence
from pathlib import Path

import pytest
import torch

from tests.drawing import write_set
from training.__main__ import main, to_rules
from training.domain.lessons import Lesson, LessonSet, Side
from training.domain.pictures import Judged
from training.domain.scores import judge
from training.infrastructure.detector import Detector
from training.infrastructure.settings import ModelSettings, Settings
from training.infrastructure.teacher import Teacher


def teacher(settings: Settings, lessons: LessonSet, **learning: float) -> Teacher:
    rules = to_rules(settings.score, lessons.dangers, lessons.lookalikes)
    return Teacher(settings.learning.model_copy(update=learning), settings.changes, rules)


@pytest.mark.parametrize(("number", "rounds"), [(0, 44), (1, 14)])
def test_each_model_learns_from_drawn_pictures(
    number: int, rounds: int, settings: Settings, lessons: LessonSet, tmp_path: Path
) -> None:
    school, model = teacher(settings, lessons, rounds=rounds), settings.models[number]
    taught = school.teach(model, lessons, tmp_path)
    found = school.find(taught.detector, model, lessons.on(Side.HIDDEN))
    total = judge(found, 0, to_rules(settings.score, lessons.dangers, lessons.lookalikes)).total
    assert taught.score > 0.3
    assert total is not None
    assert total.value > 0.2


def test_a_stopped_run_continues_where_it_was(
    settings: Settings,
    lessons: LessonSet,
    models: tuple[ModelSettings, ...],
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    whole = teacher(settings, lessons, rounds=3).teach(models[0], lessons, tmp_path / "whole")
    school = teacher(settings, lessons, rounds=3)
    measure = Teacher.find
    done: list[LessonSet] = []

    def stop(self: Teacher, detector: Detector, model: ModelSettings, pictures: Sequence[Lesson]) -> list[Judged]:
        done.append(lessons)

        if len(done) == 3:
            raise KeyboardInterrupt

        return measure(self, detector, model, pictures)

    monkeypatch.setattr(Teacher, "find", stop)

    with pytest.raises(KeyboardInterrupt):
        school.teach(models[0], lessons, tmp_path / "stopped")

    monkeypatch.undo()
    again = school.teach(models[0], lessons, tmp_path / "stopped")
    assert (again.rounds, again.best_round) == (whole.rounds, whole.best_round)
    assert again.score == pytest.approx(whole.score)

    for name, weight in whole.detector.state_dict().items():
        assert torch.allclose(again.detector.state_dict()[name], weight, atol=1e-4), name


def test_a_model_that_gets_no_better_stops_early(
    settings: Settings, lessons: LessonSet, models: tuple[ModelSettings, ...], tmp_path: Path
) -> None:
    taught = teacher(settings, lessons, rate=1e-12, patience=2).teach(models[0], lessons, tmp_path)
    assert taught.rounds == taught.best_round + 2


def test_a_set_without_holes_on_one_side_is_refused(tmp_path: Path) -> None:
    folder = tmp_path / "work"
    assert main([str(write_set(tmp_path / "set.zip", {"learning": 2, "tuning": 1})), str(folder)]) == 1
    assert not list(folder.glob("*/*/state.pt"))
    assert main([str(tmp_path / "missing.zip"), str(folder)]) == 1


def test_one_command_teaches_every_model(settings: Settings, tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    quick = settings.model_copy(update={"learning": settings.learning.model_copy(update={"rounds": 1})})
    monkeypatch.setattr("training.__main__.Settings", lambda: quick)

    def spoil(_: object, contents: dict[str, bytes]) -> None:
        contents[next(iter(contents))] = b"broken"

    file = write_set(tmp_path / "set.zip", {"learning": 6, "tuning": 2, "hidden": 2}, spoil)
    assert main([str(file), str(tmp_path / "work")]) == 0
    assert {state.parent.name for state in (tmp_path / "work").glob("*/*/state.pt")} == {"rf-detr", "d-fine"}
