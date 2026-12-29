from collections.abc import Sequence
from pathlib import Path
from typing import Protocol

import cv2
import numpy as np
from pydantic import BaseModel, Field, NonNegativeInt, PositiveInt

from vision.imaging.pixels import Box, Pixels

MODELS = Path(__file__).parents[1] / "models"
CERTAINTY = 14


class MissingModelError(Exception):
    pass


class View(BaseModel):
    side: PositiveInt
    quarters: NonNegativeInt = Field(default=0, le=3)


class FaceSettings(BaseModel):
    model: str
    certainty: float = Field(gt=0, lt=1)
    picture_views: list[View] = Field(min_length=1)
    video_views: list[View] = Field(min_length=1)


class Finder(Protocol):
    def find(self, pixels: Pixels) -> list[Box]: ...


class FaceFinder:
    def __init__(self, settings: FaceSettings, views: Sequence[View]) -> None:
        path = MODELS / settings.model

        if not path.is_file():
            raise MissingModelError(f"The model {path.name} is missing")

        self._views = views
        self._net = cv2.FaceDetectorYN.create(str(path), "", (1, 1), settings.certainty)

    def find(self, pixels: Pixels) -> list[Box]:
        return [box for view in self._views for box in self._look(pixels, view)]

    def _look(self, pixels: Pixels, view: View) -> list[Box]:
        height, width = pixels.shape[:2]
        scale = min(1.0, view.side / max(height, width))
        size = max(1, round(width * scale)), max(1, round(height * scale))
        small = cv2.resize(pixels, size, interpolation=cv2.INTER_AREA) if scale < 1 else pixels
        seen = cv2.cvtColor(np.ascontiguousarray(np.rot90(small, view.quarters)), cv2.COLOR_RGB2BGR)
        self._net.setInputSize((seen.shape[1], seen.shape[0]))
        _, found = self._net.detect(seen)

        if found is None:
            return []

        return [
            Box(left, top, left + wide, top + high)
            .turn_back(view.quarters, seen.shape[1], seen.shape[0])
            .scale(width / size[0])
            for left, top, wide, high in found[:, :4].tolist()
        ]
