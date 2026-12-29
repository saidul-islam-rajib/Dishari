from collections.abc import Sequence
from pathlib import Path

import numpy as np
import pytest

from tests.samples import IMAGING, PLATE, TICKS, detail, draw_car, draw_street, film, place, read_film
from vision.domain.files import FileKind
from vision.imaging.hiding import Hider
from vision.imaging.pixels import Pixels
from vision.imaging.plates import PlateFinder
from vision.work import remake

PLATES = IMAGING.plates
STREET = draw_street(1920, 1080)


def count(scene: Pixels) -> int:
    return len(PlateFinder(PLATES, PLATES.picture_tiles).find(np.ascontiguousarray(scene)))


def blur(scene: Pixels, tiles: Sequence[int]) -> Pixels:
    blurred = scene.copy()
    Hider([PlateFinder(PLATES, tiles)], IMAGING.hiding).hide(blurred)
    return blurred


def letters(scene: Pixels, left: int, top: int, width: int) -> Pixels:
    half = int(width * PLATE * 0.4)
    middle, height = left + width // 2, top + width * 370 // 800
    return scene[height - half // 2 : height + half // 2, middle - half : middle + half]


def test_a_street_without_plates_stays_as_it_is() -> None:
    assert np.array_equal(blur(STREET, PLATES.picture_tiles), STREET)


@pytest.mark.parametrize("tiles", [PLATES.picture_tiles, PLATES.video_tiles], ids=["picture", "video"])
@pytest.mark.parametrize("width", [120, 200, 400, 800])
@pytest.mark.parametrize(
    "look", [{}, {"is_green": True}, {"slant": 10}, {"is_dirty": True}], ids=["white", "green", "slanted", "dirty"]
)
def test_a_bangla_plate_can_not_be_read(tiles: list[int], width: int, look: dict[str, bool]) -> None:
    scene = place(STREET, draw_car(width, **look), 700, 300)
    before, after = letters(scene, 700, 300, width), letters(blur(scene, tiles), 700, 300, width)
    assert detail(after) < detail(before) / 2


@pytest.mark.parametrize(("left", "top"), [(0, 0), (1720, 0), (0, 940), (1720, 940), (860, 480)])
def test_plates_are_found_in_every_part_of_the_picture(left: int, top: int) -> None:
    scene = place(STREET, draw_car(200), left, top)
    assert count(scene) > 0
    assert count(blur(scene, PLATES.video_tiles)) == 0


@pytest.mark.parametrize("size", [(64, 64), (65, 900), (1000, 70)])
def test_a_picture_of_any_shape_is_read(size: tuple[int, int]) -> None:
    assert count(np.full((*size, 3), 90, np.uint8)) == 0


def test_a_plate_that_is_lost_for_one_frame_stays_blurred(tmp_path: Path) -> None:
    shown = place(draw_street(), draw_car(300), 300, 150)
    faint = np.array(shown // 8 + 20)
    scenes = [faint if at == 3 else shown for at in range(8)]
    source, target = tmp_path / "source", tmp_path / "target"
    film(source, range(0, TICKS, TICKS // 8), (960, 540), scenes=scenes)

    assert remake(FileKind.VIDEO, source, target, IMAGING) == {"contentType": "video/mp4"}

    frames = [pixels for _, pixels in read_film(target)]
    assert len(frames) == 8
    assert sum(count(pixels) for pixels in frames) == 0
    assert detail(letters(frames[3], 300, 150, 300)) < detail(letters(faint, 300, 150, 300)) / 2
