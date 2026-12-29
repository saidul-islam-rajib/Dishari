from __future__ import annotations

from dataclasses import dataclass
from math import ceil, floor

import numpy as np
from numpy.typing import NDArray

type Pixels = NDArray[np.uint8]


@dataclass(frozen=True, slots=True)
class Box:
    left: float
    top: float
    right: float
    bottom: float

    def scale(self, factor: float) -> Box:
        return Box(self.left * factor, self.top * factor, self.right * factor, self.bottom * factor)

    def turn_back(self, quarters: int, width: float, height: float) -> Box:
        box = self

        for _ in range(quarters % 4):
            box = Box(height - box.bottom, box.left, height - box.top, box.right)
            width, height = height, width

        return box

    def grow(self, share: float) -> Box:
        wide, high = (self.right - self.left) * share, (self.bottom - self.top) * share
        return Box(self.left - wide, self.top - high, self.right + wide, self.bottom + high)

    def cut(self, pixels: Pixels) -> Pixels:
        height, width = pixels.shape[:2]
        rows = slice(max(0, floor(self.top)), max(0, min(height, ceil(self.bottom))))
        columns = slice(max(0, floor(self.left)), max(0, min(width, ceil(self.right))))
        return pixels[rows, columns]
