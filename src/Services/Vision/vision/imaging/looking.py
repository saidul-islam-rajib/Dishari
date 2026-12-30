from collections.abc import Callable, Iterator
from hashlib import file_digest
from pathlib import Path
from tempfile import TemporaryDirectory

import av
import numpy as np
from numpy.typing import NDArray
from onnxruntime import InferenceSession, SessionOptions
from onnxruntime.capi import onnxruntime_pybind11_state as network
from PIL import Image

from vision.domain.looks import DamagedModelError, Find, LookingModel, Spot
from vision.imaging.limits import LookingSettings
from vision.imaging.pixels import Pixels
from vision.imaging.videos import COLOURS, decode

SECOND = 1000
WHITE = 255
CORNERS = 4
PICTURES, CERTAINTIES, BOXES = "pictures", "certainties", "boxes"
FAULTS = (
    network.Fail,
    network.InvalidArgument,
    network.InvalidGraph,
    network.InvalidProtobuf,
    network.NotImplemented,
    network.RuntimeException,
    ValueError,
)


class FilmReader:
    def __init__(self, settings: LookingSettings) -> None:
        self._settings = settings

    def measure(self, film: Path) -> tuple[int, int]:
        with av.open(film) as opened:
            size = opened.streams.video[0].codec_context
            return size.width, size.height

    def read(self, film: Path) -> Iterator[tuple[int, Pixels]]:
        due = 0

        with av.open(film) as opened:
            stream = opened.streams.video[0]
            stream.codec_context.thread_count = self._settings.threads

            for frame in decode(opened, stream):
                if frame.time is None or (at_ms := round(frame.time * SECOND)) < due:
                    continue

                due = (at_ms // self._settings.every_ms + 1) * self._settings.every_ms
                yield at_ms, frame.to_ndarray(format=COLOURS).astype(np.uint8, copy=False)


class HoleFinder:
    def __init__(self, model: LookingModel, file: Path, settings: LookingSettings) -> None:
        options = SessionOptions()
        options.intra_op_num_threads = settings.threads
        self._model = model
        self._types = (*model.dangers, *model.lookalikes)
        self._mean = np.array(model.mean, np.float32)
        self._deviation = np.array(model.deviation, np.float32)

        try:
            self._net = InferenceSession(file, options, providers=["CPUExecutionProvider"])
            certainties, boxes = self._run(np.zeros((model.side, model.side, 3), np.uint8))
        except FAULTS as error:
            raise DamagedModelError(model.number) from error

        if certainties.shape != (len(boxes), len(self._types)) or boxes.shape[1:] != (CORNERS,):
            raise DamagedModelError(model.number)

    def find(self, picture: Pixels) -> tuple[Find, ...]:
        certainties, boxes = self._run(picture)
        dangers = certainties[:, : len(self._model.dangers)]
        return tuple(
            Find(self._types[kind], float(dangers[place, kind]), _to_spot(boxes[place]))
            for place, kind in np.argwhere(dangers >= self._model.level)
        )

    def _run(self, picture: Pixels) -> tuple[NDArray[np.float32], NDArray[np.float32]]:
        side = (self._model.side, self._model.side)
        small = np.asarray(Image.fromarray(picture).resize(side, Image.Resampling.BILINEAR), np.float32) / WHITE
        points = ((small - self._mean) / self._deviation).transpose(2, 0, 1)
        certainties, boxes = self._net.run([CERTAINTIES, BOXES], {PICTURES: points[None]})
        return np.asarray(certainties)[0], np.asarray(boxes)[0]


class ModelShelf:
    def __init__(self, settings: LookingSettings) -> None:
        self._settings = settings
        self._taken: tuple[LookingModel, HoleFinder] | None = None

    def take(self, model: LookingModel, fetch: Callable[[Path], bool]) -> HoleFinder:
        if self._taken is None or self._taken[0] != model:
            self._taken = None
            self._taken = model, self._open(model, fetch)

        return self._taken[1]

    def _open(self, model: LookingModel, fetch: Callable[[Path], bool]) -> HoleFinder:
        with TemporaryDirectory() as folder:
            file = Path(folder, "model")

            if not fetch(file):
                raise DamagedModelError(model.number)

            with file.open("rb") as content:
                if file_digest(content, "sha256").hexdigest() != model.sha256:
                    raise DamagedModelError(model.number)

            return HoleFinder(model, file, self._settings)


def _to_spot(box: NDArray[np.float32]) -> Spot:
    middle_x, middle_y, width, height = box.tolist()
    left, right = (min(1.0, max(0.0, middle_x + side * width / 2)) for side in (-1, 1))
    top, bottom = (min(1.0, max(0.0, middle_y + side * height / 2)) for side in (-1, 1))
    return Spot(left, top, right - left, bottom - top)
