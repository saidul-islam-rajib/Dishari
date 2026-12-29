from collections.abc import Iterable, Iterator
from typing import Protocol

import cv2
import numpy as np
from onnxruntime import InferenceSession, SessionOptions
from pydantic import BaseModel, Field, PositiveInt

from vision.imaging.finding import find_model
from vision.imaging.pixels import Pixels

SEEN_SIDE = 256
MIDDLE_SIDE = 224
USUAL_COLOUR = np.array([104, 117, 123], np.float32)


class DecencySettings(BaseModel):
    model: str
    limit: float = Field(gt=0, le=1)
    threads: PositiveInt
    video_every: PositiveInt


class IndecentError(Exception):
    def __init__(self, score: float) -> None:
        super().__init__(score)
        self.score = score


class Judge(Protocol):
    def score(self, pixels: Pixels) -> float: ...


class DecencyJudge:
    def __init__(self, settings: DecencySettings) -> None:
        options = SessionOptions()
        options.intra_op_num_threads = settings.threads
        self._net = InferenceSession(find_model(settings.model), options, providers=["CPUExecutionProvider"])
        self._input = self._net.get_inputs()[0].name

    def score(self, pixels: Pixels) -> float:
        small = cv2.resize(pixels, (SEEN_SIDE, SEEN_SIDE), interpolation=cv2.INTER_AREA)
        edge = (SEEN_SIDE - MIDDLE_SIDE) // 2
        middle = small[edge:-edge, edge:-edge, ::-1].astype(np.float32) - USUAL_COLOUR
        return float(np.asarray(self._net.run(None, {self._input: middle[None]})[0])[0][1])


class Guard:
    def __init__(self, judge: Judge, limit: float, every: int = 1) -> None:
        self._judge = judge
        self._limit = limit
        self._every = every

    def check(self, pixels: Pixels) -> None:
        score = self._judge.score(pixels)

        if score >= self._limit:
            raise IndecentError(score)

    def check_all[T](self, frames: Iterable[tuple[T, Pixels]]) -> Iterator[tuple[T, Pixels]]:
        for number, frame in enumerate(frames):
            if number % self._every == 0:
                self.check(frame[1])

            yield frame
