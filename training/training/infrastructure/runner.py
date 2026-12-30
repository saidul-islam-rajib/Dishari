from collections.abc import Sequence
from pathlib import Path
from time import perf_counter

import numpy as np
import torch
from onnxruntime import InferenceSession
from onnxscript import BOOL
from onnxscript import opset18 as op
from onnxscript.onnx_types import FLOAT

from training.domain.lessons import Lesson
from training.domain.pictures import Judged
from training.infrastructure.detector import Detector, to_finds
from training.infrastructure.settings import ModelSettings
from training.infrastructure.views import Views

PICTURES = "pictures"
CERTAINTIES = "certainties"
BOXES = "boxes"
_ALL_TRUE = "_is_all_true"


def _is_all_true(values: BOOL) -> BOOL:
    return op.Cast(op.ReduceMin(op.Cast(values, to=FLOAT.dtype), keepdims=0), to=BOOL.dtype)


def export(detector: Detector, side: int, file: Path) -> None:
    detector.cpu().eval()
    torch.onnx.export(
        detector,
        (torch.zeros(1, 3, side, side),),
        file,
        input_names=[PICTURES],
        output_names=[CERTAINTIES, BOXES],
        dynamo=True,
        external_data=False,
        verbose=False,
        custom_translation_table={getattr(torch.ops.aten, _ALL_TRUE).default: _is_all_true},
    )


class Runner:
    def __init__(self, file: Path, types: Sequence[str], model: ModelSettings, most_finds: int) -> None:
        self._session = InferenceSession(file, providers=["CPUExecutionProvider"])
        self._types = types
        self._model = model
        self._most_finds = most_finds

    def find(self, lessons: Sequence[Lesson]) -> tuple[list[Judged], float]:
        judged, seconds = [], []

        for number, view in enumerate(map(Views(lessons, self._types, self._model).__getitem__, range(len(lessons)))):
            start = perf_counter()
            certainties, boxes = self._session.run([CERTAINTIES, BOXES], {PICTURES: view.points[None].numpy()})
            seconds.append(perf_counter() - start)
            finds = to_finds(torch.from_numpy(certainties), torch.from_numpy(boxes), self._types, self._most_finds)
            judged.append(Judged(lessons[number].truth, finds[0]))

        return judged, float(np.median(seconds))
