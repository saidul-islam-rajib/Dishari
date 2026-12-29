from pathlib import Path

import numpy as np
import pytest
from PIL import Image

from tests.samples import IMAGING, TICKS, CalmJudge, draw_street, film
from vision.domain.files import FileKind
from vision.imaging import pictures, videos
from vision.imaging.decency import DecencyJudge, Guard, IndecentError
from vision.imaging.hiding import Hider
from vision.imaging.pixels import Pixels
from vision.work import remake

STREET = draw_street()
HIDER = Hider([], IMAGING.hiding)


class SetScores:
    def __init__(self, *scores: float) -> None:
        self._scores = list(scores)
        self.asked = 0

    def score(self, pixels: Pixels) -> float:
        del pixels
        self.asked += 1
        return self._scores.pop(0) if self._scores else 0


@pytest.mark.parametrize(("score", "is_locked"), [(0.79, False), (0.8, True), (0.81, True), (1, True)])
def test_a_score_at_the_limit_locks(tmp_path: Path, score: float, *, is_locked: bool) -> None:
    source, target = tmp_path / "source", tmp_path / "target"
    Image.fromarray(STREET).save(source, "PNG")
    guard = Guard(SetScores(score), 0.8)

    if is_locked:
        with pytest.raises(IndecentError) as error:
            pictures.remake(source, target, IMAGING.picture, guard, HIDER)
        assert error.value.score == score
    else:
        pictures.remake(source, target, IMAGING.picture, guard, HIDER)

    assert target.exists() != is_locked


@pytest.mark.parametrize("bad", [0, 4, 9])
def test_one_bad_frame_locks_the_whole_video(tmp_path: Path, bad: int) -> None:
    source = tmp_path / "source"
    film(source, range(0, TICKS, TICKS // 10))
    judge = SetScores(*[0.0] * bad, 0.95)
    with pytest.raises(IndecentError):
        videos.remake(source, tmp_path / "target", IMAGING.video, Guard(judge, 0.8), HIDER)
    assert judge.asked == bad + 1


def test_a_video_is_judged_as_often_as_set() -> None:
    judge = SetScores()
    frames = [(at, STREET) for at in range(10)]
    assert [name for name, _ in Guard(judge, 0.8, 3).check_all(frames)] == list(range(10))
    assert judge.asked == 4


def test_the_real_model_finds_a_street_harmless() -> None:
    judge = DecencyJudge(IMAGING.decency)
    assert 0 <= judge.score(STREET) < 0.2
    assert 0 <= judge.score(np.zeros((70, 900, 3), np.uint8)) < 0.5


@pytest.mark.parametrize("kind", list(FileKind))
def test_the_answer_of_the_work_holds_the_score_and_no_copy(tmp_path: Path, kind: FileKind) -> None:
    source, target = tmp_path / "source", tmp_path / "target"

    if kind == FileKind.VIDEO:
        film(source, [0])
    else:
        Image.fromarray(STREET).save(source, "PNG")

    strict = IMAGING.model_copy(update={"decency": IMAGING.decency.model_copy(update={"limit": 1e-9})})
    answer = remake(kind, source, target, strict)
    assert list(answer) == ["score"]
    assert CalmJudge().score(STREET) < float(answer["score"]) < 0.2
