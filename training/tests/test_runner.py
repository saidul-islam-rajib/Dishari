import json
from hashlib import sha256
from io import BytesIO
from pathlib import Path
from zipfile import ZipFile

import pytest

from tests.drawing import write_set
from tests.test_teacher import teacher
from training.__main__ import main
from training.domain.lessons import LessonError, LessonSet, Side
from training.infrastructure.live import LiveModel
from training.infrastructure.runner import Runner, export
from training.infrastructure.settings import Settings


@pytest.mark.parametrize("number", [0, 1])
def test_the_exported_network_finds_the_same_as_the_model(
    number: int, settings: Settings, lessons: LessonSet, tmp_path: Path
) -> None:
    model = settings.models[number]
    school = teacher(settings, lessons, rounds=2)
    detector = school.teach(model, lessons, tmp_path).detector
    pictures = lessons.on(Side.HIDDEN)
    before = school.find(detector, model, pictures)
    export(detector, model.side, tmp_path / "model.onnx")
    after, seconds = Runner(tmp_path / "model.onnx", lessons.types, model, settings.learning.most_finds).find(pictures)
    assert seconds > 0

    for first, second in zip(before, after, strict=True):
        assert [find.certainty for find in second.finds] == pytest.approx(
            [find.certainty for find in first.finds], abs=1e-3
        )


def test_one_command_leaves_one_package_with_its_facts(
    settings: Settings, tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    quick = settings.model_copy(update={"learning": settings.learning.model_copy(update={"rounds": 1})})
    monkeypatch.setattr("training.__main__.Settings", lambda: quick)

    def spoil(_: object, contents: dict[str, bytes]) -> None:
        contents[next(iter(contents))] = b"broken"

    file = write_set(tmp_path / "set.zip", {"learning": 6, "tuning": 2, "hidden": 2}, spoil)
    work = tmp_path / "work"
    assert main([str(file), str(work)]) == 0
    assert {state.parent.name for state in work.glob("*/*/state.pt")} == {"rf-detr", "d-fine"}

    (packed,) = work.glob("*.zip")
    assert packed.with_suffix(".md").exists()

    with ZipFile(packed) as package:
        facts = json.loads(package.read(settings.result.facts))
        network = package.read(facts["network"]["file"])

    assert facts["network"]["sha256"] == sha256(network).hexdigest()
    assert facts["set"] == {"number": 3, "sha256": sha256(file.read_bytes()).hexdigest(), "missing": ["water"]}
    assert facts["dangers"] == ["pothole", "water"]
    assert [part["name"] for part in facts["scores"]["types"]] == facts["dangers"]
    assert facts["scores"]["conditions"][0]["name"] == "light.day"
    assert facts["licence"] == "Apache-2.0"
    assert len(facts["comparison"]["others"]) == 1
    assert facts["madeAt"]
    assert "against" not in facts

    again = tmp_path / "again"
    assert main([str(file), str(again), "--live", str(packed)]) == 0
    (next_one,) = again.glob("*.zip")

    with ZipFile(next_one) as package:
        against = json.loads(package.read(settings.result.facts))["against"]

    assert against["sha256"] == facts["network"]["sha256"]
    known = facts["scores"]
    assert against["scores"]["all"] == known["all"]
    assert against["scores"]["conditions"] == known["conditions"]

    for content, reason in ((b"nothing", "can't be read"), (_damaged(packed), "damaged")):
        wrong = tmp_path / "wrong.zip"
        wrong.write_bytes(content)

        with pytest.raises(LessonError, match=reason):
            LiveModel(wrong, tmp_path, settings.result)

    assert main([str(file), str(again), "--live", str(tmp_path / "missing.zip")]) == 1


def _damaged(package: Path) -> bytes:
    content = BytesIO()

    with ZipFile(package) as whole, ZipFile(content, "w") as copy:
        for name in whole.namelist():
            copy.writestr(name, whole.read(name) + (b"" if name.endswith(".json") else b"more"))

    return content.getvalue()
