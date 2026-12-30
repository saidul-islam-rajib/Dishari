from collections.abc import Sequence
from dataclasses import dataclass, replace

import numpy as np
import torch
from PIL import Image, ImageEnhance, ImageFilter, ImageOps
from torch.utils.data import Dataset

from training.domain.lessons import Lesson
from training.domain.pictures import Box
from training.infrastructure.settings import ChangeSettings, ModelInput


@dataclass(frozen=True)
class View:
    points: torch.Tensor
    types: torch.Tensor
    boxes: torch.Tensor


class Views(Dataset[View]):
    def __init__(
        self,
        lessons: Sequence[Lesson],
        types: Sequence[str],
        model: ModelInput,
        changes: ChangeSettings | None = None,
        seed: tuple[int, ...] = (),
    ) -> None:
        self._lessons = lessons
        self._types = {name: number for number, name in enumerate(types)}
        self._model = model
        self._changes = changes
        self._seed = seed

    def __len__(self) -> int:
        return len(self._lessons)

    def __getitem__(self, index: int) -> View:
        lesson = self._lessons[index]
        boxes = lesson.truth.boxes

        picture = read_picture(lesson)

        if self._changes:
            picture, boxes = change(picture, boxes, self._changes, np.random.default_rng((*self._seed, index)))

        middles = [(box.left + box.width / 2, box.top + box.height / 2, box.width, box.height) for box in boxes]
        return View(
            points=to_points(picture, self._model),
            types=torch.tensor([self._types[box.type] for box in boxes], dtype=torch.long),
            boxes=torch.tensor(middles, dtype=torch.float32).reshape(-1, 4),
        )


def read_picture(lesson: Lesson) -> Image.Image:
    with Image.open(lesson.file) as opened:
        return opened.convert("RGB")


def to_points(picture: Image.Image, model: ModelInput) -> torch.Tensor:
    small = picture.resize((model.side, model.side), Image.Resampling.BILINEAR)
    points = np.asarray(small, dtype=np.float32) / 255
    even = (points - np.array(model.mean, dtype=np.float32)) / np.array(model.deviation, dtype=np.float32)
    return torch.from_numpy(even.transpose(2, 0, 1).copy())


def change(
    picture: Image.Image, boxes: tuple[Box, ...], settings: ChangeSettings, chance: np.random.Generator
) -> tuple[Image.Image, tuple[Box, ...]]:
    if chance.random() < settings.cropped:
        picture, boxes = _crop(picture, boxes, settings, chance)

    if chance.random() < settings.mirrored:
        picture = ImageOps.mirror(picture)
        boxes = tuple(replace(box, left=1 - box.left - box.width) for box in boxes)

    picture = ImageEnhance.Brightness(picture).enhance(1 + chance.uniform(-1, 1) * settings.brightness)
    picture = ImageEnhance.Contrast(picture).enhance(1 + chance.uniform(-1, 1) * settings.contrast)

    if chance.random() < settings.blurred:
        picture = picture.filter(ImageFilter.GaussianBlur(chance.uniform(0, settings.most_blur)))

    return picture, boxes


def _crop(
    picture: Image.Image, boxes: tuple[Box, ...], settings: ChangeSettings, chance: np.random.Generator
) -> tuple[Image.Image, tuple[Box, ...]]:
    share = chance.uniform(settings.smallest_crop, 1)
    left, top = chance.uniform(0, 1 - share, 2)
    cut = [_cut(box, left, top, share) for box in boxes]

    if any(
        0 < part.width * part.height < settings.fewest_left * _size(box, share)
        for box, part in zip(boxes, cut, strict=True)
    ):
        return picture, boxes

    edges = (left * picture.width, top * picture.height, (left + share) * picture.width, (top + share) * picture.height)
    kept = tuple(part for part in cut if part.width * part.height > 0)
    return picture.crop(edges), kept


def _size(box: Box, share: float) -> float:
    return box.width * box.height / share**2


def _cut(box: Box, left: float, top: float, share: float) -> Box:
    first = np.clip(np.array([box.left - left, box.top - top]) / share, 0, 1)
    last = np.clip(np.array([box.left + box.width - left, box.top + box.height - top]) / share, 0, 1)
    width, height = last - first
    return Box(box.type, float(first[0]), float(first[1]), float(width), float(height))
