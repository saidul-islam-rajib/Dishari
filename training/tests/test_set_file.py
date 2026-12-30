from collections.abc import Callable
from pathlib import Path
from typing import Any

import pytest

from tests.drawing import write_set
from training.domain.lessons import LessonError, LessonSet, Side
from training.infrastructure.set_file import read_set
from training.infrastructure.settings import Settings

SIDES = {"learning": 3, "tuning": 1, "hidden": 1}


def read(folder: Path, settings: Settings, change: Callable[[Any, dict[str, bytes]], None] | None = None) -> LessonSet:
    return read_set(write_set(folder / "set.zip", SIDES, change), folder / "pictures", settings.package)


def test_a_set_gives_its_pictures_and_marks(lessons: LessonSet) -> None:
    assert (lessons.number, lessons.broken, len(lessons.fingerprint)) == (3, (), 64)
    assert [len(lessons.on(side)) for side in Side] == [48, 12, 12]
    first = lessons.lessons[0]
    assert first.file.stat().st_size > 0
    assert first.truth.boxes[0].type == "pothole"
    assert lessons.types == ("pothole", "water", "shadow")
    assert lessons.missing == ("water",)
    lessons.check()


def test_a_broken_missing_or_too_large_picture_is_left_out(tmp_path: Path, settings: Settings) -> None:
    def spoil(_: object, contents: dict[str, bytes]) -> None:
        names = list(contents)
        contents[names[0]] = b"no picture"
        contents[names[1]] = contents[names[1]][:300]
        del contents[names[2]]

    lessons = read(tmp_path, settings, spoil)
    assert len(lessons.broken) == 3
    assert len(lessons.lessons) == 2

    with pytest.raises(LessonError, match="learning"):
        lessons.check()

    for limit in ("most_picture_bytes", "most_picture_points"):
        strict = settings.package.model_copy(update={limit: 10})
        assert read_set(tmp_path / "set.zip", tmp_path / "again", strict).lessons == ()


@pytest.mark.parametrize("name", ["../outside", "pictures/../../outside", "/etc/passwd", "pictures/a b"])
def test_a_name_that_leaves_the_folder_is_refused(name: str, tmp_path: Path, settings: Settings) -> None:
    def rename(facts: Any, _: dict[str, bytes]) -> None:
        facts["pictures"][0]["file"] = name

    with pytest.raises(LessonError, match="isn't allowed"):
        read(tmp_path, settings, rename)


def test_a_damaged_file_or_wrong_facts_are_refused(tmp_path: Path, settings: Settings) -> None:
    def forget(facts: Any, _: dict[str, bytes]) -> None:
        del facts["names"]

    with pytest.raises(LessonError, match=r"set\.zip"):
        read(tmp_path, settings, forget)

    damaged = tmp_path / "damaged.zip"
    damaged.write_bytes((tmp_path / "set.zip").read_bytes()[:500])

    for file in (damaged, tmp_path / "missing.zip"):
        with pytest.raises(LessonError, match=file.stem):
            read_set(file, tmp_path / "pictures", settings.package)
