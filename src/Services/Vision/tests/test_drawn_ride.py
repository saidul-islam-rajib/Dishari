import json
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile

import pytest

from tests.drawn_ride import FILM, HOLE, LEVEL, MODELS, RATE, SECONDS, SIDE, SIZE, SPEED, TYPES, network, point
from tests.samples import IMAGING
from vision.domain.looks import LookingModel
from vision.imaging.looking import FilmReader, HoleFinder
from vision.infrastructure.settings import ROOT

SAMPLES = ROOT.parents[2] / "tests" / "models"


@pytest.mark.parametrize("name", MODELS)
def test_the_kept_model_finds_the_hole_where_it_was_drawn(name: str, tmp_path: Path) -> None:
    with ZipFile(SAMPLES / name) as packed:
        facts, content = json.loads(packed.read("model.json")), packed.read("model.onnx")

    file = tmp_path / "model"
    file.write_bytes(content)
    model = LookingModel(
        1, "model", sha256(content).hexdigest(), SIDE, (0, 0, 0), (1, 1, 1), TYPES[:1], TYPES[1:], LEVEL
    )
    finder = HoleFinder(model, file, IMAGING.looking)
    looks = [(at, finder.find(picture)) for at, picture in FilmReader(IMAGING.looking).read(SAMPLES / FILM)]
    near = [(at, finds) for at, finds in looks if 2.5 < HOLE[0] - at / 1000 * SPEED < 10]

    assert content == network(MODELS[name])
    assert facts["network"]["sha256"] == model.sha256
    assert FilmReader(IMAGING.looking).measure(SAMPLES / FILM) == SIZE
    assert looks[-1][0] >= (SECONDS - 1) * 1000 - 1000 // RATE
    assert len(near) >= 5
    assert not looks[-1][1]

    for at, finds in near:
        (find,) = finds
        across, down = point(HOLE[0] - at / 1000 * SPEED, HOLE[1])
        assert find.type == TYPES[0]
        assert find.certainty == pytest.approx(MODELS[name])
        assert find.spot.left + find.spot.width / 2 == pytest.approx(across / SIZE[0], abs=0.01)
        assert find.spot.top + find.spot.height / 2 == pytest.approx(down / SIZE[1], abs=0.02)
