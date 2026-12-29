from pathlib import Path

import numpy as np
import pytest
from PIL import Image

from tests.samples import IMAGING, TICKS, draw_face, draw_street, film, place, read_film
from vision.domain.files import FileKind
from vision.imaging.finding import FaceFinder, MissingModelError
from vision.imaging.hiding import Hider
from vision.imaging.pixels import Pixels
from vision.work import remake

FACES = IMAGING.faces
STREET = draw_street()


def blur(scene: Pixels) -> Pixels:
    blurred = scene.copy()
    Hider([FaceFinder(FACES, FACES.picture_views)], IMAGING.hiding).hide(blurred)
    return blurred


def count(scene: Pixels) -> int:
    return len(FaceFinder(FACES, FACES.picture_views[:1]).find(scene))


def detail(area: Pixels) -> float:
    return float(np.abs(np.diff(area.astype(int), axis=1)).max())


def test_a_street_without_faces_stays_as_it_is() -> None:
    assert np.array_equal(blur(STREET), STREET)


@pytest.mark.parametrize("size", [36, 48, 120, 400])
def test_small_and_large_faces_can_not_be_read(size: int) -> None:
    scene = place(STREET, draw_face(size), 300, 60)
    blurred = blur(scene)
    middle = slice(60 + size * 2 // 5, 60 + size * 4 // 5), slice(300 + size // 3, 300 + size * 2 // 3)
    assert count(scene) > 0
    assert count(blurred) == 0
    assert detail(blurred[middle]) < detail(scene[middle]) / 2


def test_many_faces_are_all_blurred_and_the_rest_stays() -> None:
    scene = STREET

    for left in range(20, 900, 110):
        scene = place(scene, draw_face(90), left, 200)

    assert count(scene) == 8
    blurred = blur(scene)
    assert count(blurred) == 0
    assert np.array_equal(blurred[400:], scene[400:])


@pytest.mark.parametrize(("left", "top"), [(-20, 200), (870, 200), (400, -15), (400, 440)])
def test_a_face_at_the_edge_is_blurred(left: int, top: int) -> None:
    scene = place(STREET, draw_face(120), left, top)
    assert count(scene) == 1
    assert count(blur(scene)) == 0


@pytest.mark.parametrize("quarters", [1, 2, 3])
def test_a_sideways_face_is_blurred_at_its_own_place(quarters: int) -> None:
    upright = place(STREET, draw_face(200), 100, 40)
    turned = np.ascontiguousarray(np.rot90(upright, quarters))
    back = np.rot90(blur(turned), -quarters)
    assert detail(back[120:200, 160:240]) < detail(upright[120:200, 160:240]) / 2
    assert np.array_equal(back[:, 500:], upright[:, 500:])


@pytest.mark.parametrize("seen", [0, 4, 9])
def test_a_face_seen_in_one_frame_only_is_blurred(tmp_path: Path, seen: int) -> None:
    face = place(STREET, draw_face(120), 300, 100)
    scenes = [face if at == seen else STREET for at in range(10)]
    source, target = tmp_path / "source", tmp_path / "target"
    film(source, range(0, TICKS, TICKS // 10), (960, 540), scenes=scenes)

    assert remake(FileKind.VIDEO, source, target, IMAGING) == {"contentType": "video/mp4"}

    frames = [pixels for _, pixels in read_film(target)]
    assert len(frames) == 10
    assert sum(count(np.ascontiguousarray(pixels)) for pixels in frames) == 0


def test_the_copy_of_a_picture_has_no_readable_face(tmp_path: Path) -> None:
    source, target = tmp_path / "source", tmp_path / "target"
    Image.fromarray(place(STREET, draw_face(120), 300, 100)).save(source, "PNG")
    assert remake(FileKind.PICTURE, source, target, IMAGING) == {"contentType": "image/jpeg"}
    assert count(np.array(Image.open(target))) == 0


def test_a_missing_model_is_told_at_once() -> None:
    with pytest.raises(MissingModelError):
        FaceFinder(FACES.model_copy(update={"model": "other.onnx"}), FACES.picture_views)
