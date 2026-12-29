import numpy as np
import pytest

from vision.imaging.hiding import Hider, HidingSettings
from vision.imaging.pixels import Box, Pixels

PLACE = Box(10, 10, 20, 20)


class SeenAt:
    def __init__(self, *moments: int, every: int = 1) -> None:
        self._moments = moments
        self.every = every
        self.looks = 0

    def find(self, pixels: Pixels) -> list[Box]:
        self.looks += 1
        return [PLACE] if int(pixels[-1, -1, 0]) in self._moments else []


def scene(moment: int) -> Pixels:
    pixels = np.indices((40, 40)).sum(axis=0).astype(np.uint8) % 2 * 255
    colours = np.stack([pixels] * 3, axis=2)
    colours[-1, -1] = moment
    return colours


def hidden(count: int, around: int, *moments: int) -> list[int]:
    hider = Hider([SeenAt(*moments)], HidingSettings(margin=0, spots=1, frames_around=around))
    done = list(hider.hide_all((at, scene(at)) for at in range(count)))
    assert [name for name, _ in done] == list(range(count))
    return [name for name, pixels in done if np.ptp(pixels[10:20, 10:20]) == 0]


@pytest.mark.parametrize(
    ("count", "around", "moments", "expected"),
    [
        (10, 2, [5], [3, 4, 5, 6, 7]),
        (10, 2, [0], [0, 1, 2]),
        (10, 2, [9], [7, 8, 9]),
        (10, 0, [5], [5]),
        (3, 5, [1], [0, 1, 2]),
        (1, 3, [0], [0]),
        (12, 1, [3, 5], [2, 3, 4, 5, 6]),
        (0, 3, [], []),
    ],
)
def test_the_frames_around_are_covered_too(count: int, around: int, moments: list[int], expected: list[int]) -> None:
    assert hidden(count, around, *moments) == expected


def test_a_slow_finder_looks_at_some_frames_and_still_covers_all_of_them() -> None:
    finder = SeenAt(*range(10), every=3)
    hider = Hider([finder], HidingSettings(margin=0, spots=1, frames_around=2))
    done = list(hider.hide_all((at, scene(at)) for at in range(10)))
    assert finder.looks == 4
    assert all(np.ptp(pixels[10:20, 10:20]) == 0 for _, pixels in done)


def test_only_the_place_with_its_margin_is_covered() -> None:
    pixels = scene(1)
    Hider([SeenAt(1)], HidingSettings(margin=0.5, spots=1, frames_around=0)).hide(pixels)
    changed = np.argwhere((pixels != scene(1)).any(axis=2))
    assert (changed.min(axis=0).tolist(), changed.max(axis=0).tolist()) == ([5, 5], [24, 24])


@pytest.mark.parametrize("box", [Box(-30, -30, -10, -10), Box(50, 50, 60, 60), Box(5, 5, 5, 5)])
def test_a_place_outside_the_picture_changes_nothing(box: Box) -> None:
    assert box.cut(scene(1)).size == 0


@pytest.mark.parametrize("quarters", [0, 1, 2, 3])
def test_a_place_is_turned_back(quarters: int) -> None:
    pixels = np.zeros((30, 50, 3), np.uint8)
    pixels[4:9, 12:20] = 1
    turned = np.rot90(pixels, quarters)
    rows, columns = np.nonzero(turned[:, :, 0])
    box = Box(float(columns.min()), float(rows.min()), float(columns.max() + 1), float(rows.max() + 1))
    assert box.turn_back(quarters, turned.shape[1], turned.shape[0]) == Box(12, 4, 20, 9)
