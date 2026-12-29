from collections import deque
from collections.abc import Iterable, Iterator, Sequence
from itertools import chain

import cv2
from pydantic import BaseModel, NonNegativeFloat, NonNegativeInt, PositiveInt

from vision.imaging.finding import Finder
from vision.imaging.pixels import Box, Pixels


class HidingSettings(BaseModel):
    margin: NonNegativeFloat
    spots: PositiveInt
    frames_around: NonNegativeInt


class Hider:
    def __init__(self, finders: Sequence[Finder], settings: HidingSettings) -> None:
        self._finders = finders
        self._settings = settings

    def hide(self, pixels: Pixels) -> None:
        self._cover(pixels, self._find(pixels))

    def hide_all[T](self, frames: Iterable[tuple[T, Pixels]]) -> Iterator[tuple[T, Pixels]]:
        around = self._settings.frames_around
        waiting: deque[tuple[T, Pixels]] = deque()
        boxes: deque[list[Box]] = deque(maxlen=2 * around + 1)

        for number, (name, pixels) in enumerate(frames):
            waiting.append((name, pixels))
            boxes.append(self._find(pixels, number))

            if len(waiting) > around:
                yield self._finish(waiting.popleft(), boxes)

        while waiting:
            if len(boxes) > around + len(waiting):
                boxes.popleft()
            yield self._finish(waiting.popleft(), boxes)

    def _finish[T](self, frame: tuple[T, Pixels], boxes: Iterable[list[Box]]) -> tuple[T, Pixels]:
        self._cover(frame[1], chain.from_iterable(boxes))
        return frame

    def _find(self, pixels: Pixels, number: int = 0) -> list[Box]:
        return [box for finder in self._finders if number % finder.every == 0 for box in finder.find(pixels)]

    def _cover(self, pixels: Pixels, boxes: Iterable[Box]) -> None:
        for box in boxes:
            area = box.grow(self._settings.margin).cut(pixels)

            if area.size == 0:
                continue

            height, width = area.shape[:2]
            spots = min(self._settings.spots, width), min(self._settings.spots, height)
            rough = cv2.resize(area, spots, interpolation=cv2.INTER_AREA)
            area[:] = cv2.resize(rough, (width, height), interpolation=cv2.INTER_LINEAR)
