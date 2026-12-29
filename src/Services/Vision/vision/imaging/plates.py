from collections.abc import Iterator, Sequence
from math import ceil
from typing import TYPE_CHECKING

import cv2
import numpy as np
from onnxruntime import InferenceSession, SessionOptions
from pydantic import BaseModel, Field, PositiveInt

from vision.imaging.finding import find_model
from vision.imaging.pixels import Box, Pixels

if TYPE_CHECKING:
    from numpy.typing import NDArray

EMPTY = 114
FULL = 255


class PlateSettings(BaseModel):
    model: str
    certainty: float = Field(gt=0, lt=1)
    overlap: float = Field(ge=0, lt=1)
    threads: PositiveInt
    picture_tiles: list[PositiveInt] = Field(min_length=1)
    video_tiles: list[PositiveInt] = Field(min_length=1)
    video_every: PositiveInt


class PlateFinder:
    def __init__(self, settings: PlateSettings, tiles: Sequence[int], every: int = 1) -> None:
        options = SessionOptions()
        options.intra_op_num_threads = settings.threads
        self._net = InferenceSession(find_model(settings.model), options, providers=["CPUExecutionProvider"])
        self._input = self._net.get_inputs()[0]
        self._settings = settings
        self._tiles = tiles
        self._every = every

    @property
    def every(self) -> int:
        return self._every

    def find(self, pixels: Pixels) -> list[Box]:
        height, width = pixels.shape[:2]
        sides = sorted({min(side, max(height, width)) for side in self._tiles})
        return [
            box
            for side in sides
            for top in self._spread(height, side)
            for left in self._spread(width, side)
            for box in self._look(pixels[top : top + side, left : left + side], left, top)
        ]

    def _spread(self, length: int, side: int) -> Iterator[int]:
        rest = max(0, length - side)
        steps = ceil(rest / (side * (1 - self._settings.overlap)))
        return (round(rest * step / max(1, steps)) for step in range(steps + 1))

    def _look(self, tile: Pixels, left: int, top: int) -> Iterator[Box]:
        side = self._input.shape[-1]
        scale = side / max(tile.shape[:2])
        size = max(1, round(tile.shape[1] * scale)), max(1, round(tile.shape[0] * scale))
        fitted = np.full((side, side, 3), EMPTY, np.uint8)
        way = cv2.INTER_AREA if scale < 1 else cv2.INTER_LINEAR
        fitted[: size[1], : size[0]] = cv2.resize(tile, size, interpolation=way)
        entry = (fitted.transpose(2, 0, 1)[None] / FULL).astype(np.float32)
        found: NDArray[np.float32] = np.asarray(self._net.run(None, {self._input.name: entry})[0])

        for _, x1, y1, x2, y2, _, certainty in found.tolist():
            if certainty >= self._settings.certainty:
                yield Box(x1 / scale + left, y1 / scale + top, x2 / scale + left, y2 / scale + top)
