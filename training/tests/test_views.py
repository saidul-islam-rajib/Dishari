import numpy as np
import pytest
import torch
from PIL import Image

from training.domain.lessons import LessonSet
from training.domain.pictures import Box
from training.infrastructure.detector import collate, to_finds
from training.infrastructure.settings import ChangeSettings, ModelSettings, Settings
from training.infrastructure.views import Views, change

CALM = ChangeSettings(
    mirrored=0, brightness=0, contrast=0, blurred=0, most_blur=0, cropped=0, smallest_crop=0.5, fewest_left=0.5
)
SIZE = 200


def painted(box: Box) -> Image.Image:
    points = np.zeros((SIZE, SIZE, 3), dtype=np.uint8)
    top, left = round(box.top * SIZE), round(box.left * SIZE)
    points[top : top + round(box.height * SIZE), left : left + round(box.width * SIZE)] = 255
    return Image.fromarray(points)


def bright_part(picture: Image.Image) -> tuple[float, float, float, float]:
    rows, columns = np.nonzero(np.asarray(picture.convert("L")) > 127)
    left, top = columns.min() / picture.width, rows.min() / picture.height
    return left, top, (columns.max() + 1) / picture.width - left, (rows.max() + 1) / picture.height - top


def test_a_calm_change_keeps_everything() -> None:
    box = Box("pothole", 0.1, 0.2, 0.3, 0.1)
    picture, boxes = change(painted(box), (box,), CALM, np.random.default_rng(1))
    assert boxes == (box,)
    assert np.array_equal(np.asarray(picture), np.asarray(painted(box)))


@pytest.mark.parametrize("settings", [CALM.model_copy(update={"mirrored": 1}), CALM.model_copy(update={"cropped": 1})])
def test_the_box_stays_on_the_hole(settings: ChangeSettings) -> None:
    box = Box("pothole", 0.4, 0.45, 0.1, 0.1)
    moved = 0

    for seed in range(20):
        picture, boxes = change(painted(box), (box,), settings, np.random.default_rng(seed))

        for kept in boxes:
            assert bright_part(picture) == pytest.approx((kept.left, kept.top, kept.width, kept.height), abs=0.02)
            moved += kept != box

    assert moved > 10


def test_a_crop_never_cuts_a_hole_in_two() -> None:
    box = Box("pothole", 0.05, 0.05, 0.4, 0.4)
    settings = CALM.model_copy(update={"cropped": 1})
    kept = [change(painted(box), (box,), settings, np.random.default_rng(seed))[1] for seed in range(60)]
    shares = [boxes[0].width * boxes[0].height for boxes in kept if boxes]
    assert min(shares) >= box.width * box.height * settings.fewest_left
    far = Box("pothole", 0, 0, 0.02, 0.02)
    assert () in [change(painted(far), (far,), settings, np.random.default_rng(seed))[1] for seed in range(20)]


def test_the_same_round_gives_the_same_views(
    lessons: LessonSet, settings: Settings, models: tuple[ModelSettings, ...]
) -> None:
    def view(number: int) -> torch.Tensor:
        return Views(lessons.lessons, lessons.types, models[0], settings.changes, (1, number))[2].points

    assert torch.equal(view(1), view(1))
    assert not torch.equal(view(1), view(2))
    plain = Views(lessons.lessons, lessons.types, models[0])
    assert plain[0].points.shape == (3, models[0].side, models[0].side)
    pictures, labels = collate([plain[0], plain[3], plain[2]])
    assert pictures.shape[0] == 3
    assert [len(label["boxes"]) for label in labels] == [
        len(lessons.lessons[number].truth.boxes) for number in (0, 3, 2)
    ]


def test_finds_come_from_the_surest_and_stay_in_the_picture() -> None:
    certainties = torch.tensor([[[0.1, 0.9], [0.8, 0.2]]])
    boxes = torch.tensor([[[0.5, 0.5, 0.2, 0.4], [0.0, 1.0, 0.2, 0.2]]])
    first, second = to_finds(certainties, boxes, ("pothole", "shadow"), 2)[0]
    assert first.box.type == "shadow"
    assert first.certainty == pytest.approx(0.9)
    assert first.box.left == pytest.approx(0.4)
    kept = second.box
    assert (kept.left, kept.top, kept.width, kept.height) == pytest.approx((0, 0.9, 0.1, 0.1))
    assert len(to_finds(certainties, boxes, ("pothole", "shadow"), 100)[0]) == 4
