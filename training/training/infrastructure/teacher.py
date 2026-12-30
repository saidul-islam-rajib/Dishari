import logging
import math
from collections.abc import Sequence
from dataclasses import dataclass
from pathlib import Path
from typing import Protocol, cast

import torch
from torch import nn
from torch.optim import AdamW
from torch.optim.lr_scheduler import LambdaLR
from torch.optim.swa_utils import AveragedModel
from torch.utils.data import DataLoader

from training.domain.lessons import Lesson, LessonSet, Side
from training.domain.pictures import Find, Judged
from training.domain.scores import ScoreRules, judge
from training.infrastructure.detector import Detector, collate, find_device, load_weights, to_finds
from training.infrastructure.settings import ChangeSettings, LearningSettings, ModelSettings
from training.infrastructure.views import View, Views

_log = logging.getLogger(__name__)


@dataclass(frozen=True)
class Taught:
    detector: Detector
    folder: Path
    rounds: int
    best_round: int
    score: float


class _Kept(Protocol):
    def state_dict(self) -> dict[str, object]: ...

    def load_state_dict(self, state_dict: dict[str, object], /) -> object: ...


@dataclass
class _Progress:
    done: int = 0
    best_round: int = 0
    best: float = -1.0


class Teacher:
    def __init__(self, learning: LearningSettings, changes: ChangeSettings, rules: ScoreRules) -> None:
        self._learning = learning
        self._changes = changes
        self._rules = rules
        self._device = find_device()

    def teach(self, model: ModelSettings, lessons: LessonSet, folder: Path) -> Taught:
        lessons.check()
        folder.mkdir(parents=True, exist_ok=True)
        torch.manual_seed(self._learning.seed)
        detector = Detector(model, lessons.types).to(self._device)
        average = AveragedModel(detector, avg_fn=self._blend, use_buffers=True)
        learning = lessons.on(Side.LEARNING)
        steps = math.ceil(len(learning) / self._learning.batch)
        optimizer = AdamW(
            detector.groups(self._learning.rate, self._learning.backbone_share), weight_decay=self._learning.decay
        )
        schedule = LambdaLR(optimizer, lambda step: self._share_of_rate(step, steps * self._learning.rounds))
        parts: dict[str, _Kept] = {
            "detector": detector,
            "average": average,
            "optimizer": optimizer,
            "schedule": schedule,
        }
        state, best = folder / "state.pt", folder / "best.pt"
        progress = _resume(state, parts, self._device)

        while progress.done < self._learning.rounds and progress.done - progress.best_round < self._learning.patience:
            number = progress.done + 1
            loss = self._learn(detector, average, optimizer, schedule, self._views(model, lessons, number))
            score = self._measure(cast("Detector", average.module), model, lessons.on(Side.TUNING))
            progress.done = number

            if score > progress.best:
                progress.best, progress.best_round = score, number
                _save(best, average.module.state_dict())

            _save(state, {"progress": vars(progress), **{name: part.state_dict() for name, part in parts.items()}})
            _log.info("%s round %d: loss %.3f, tuning score %.3f", model.name, number, loss, score)

        detector.load_state_dict(load_weights(best, self._device))
        return Taught(detector.eval(), folder, progress.done, progress.best_round, progress.best)

    def find(self, detector: Detector, model: ModelSettings, lessons: Sequence[Lesson]) -> list[Judged]:
        views = DataLoader(
            Views(lessons, detector.types, model),
            batch_size=self._learning.batch,
            num_workers=self._learning.workers,
            collate_fn=collate,
        )
        finds: list[tuple[Find, ...]] = []
        detector.eval()

        with torch.inference_mode():
            for pictures, _ in views:
                certainties, boxes = detector(pictures.to(self._device))
                finds += to_finds(certainties, boxes, detector.types, self._learning.most_finds)

        return [Judged(lesson.truth, found) for lesson, found in zip(lessons, finds, strict=True)]

    def _measure(self, detector: Detector, model: ModelSettings, lessons: Sequence[Lesson]) -> float:
        total = judge(self.find(detector, model, lessons), 0, self._rules).total
        return total.value if total else 0

    def _views(self, model: ModelSettings, lessons: LessonSet, number: int) -> DataLoader[View]:
        seed = self._learning.seed
        return DataLoader[View](
            Views(lessons.on(Side.LEARNING), lessons.types, model, self._changes, (seed, number)),
            batch_size=self._learning.batch,
            shuffle=True,
            generator=torch.Generator().manual_seed(seed + number),
            num_workers=self._learning.workers,
            collate_fn=collate,
        )

    def _learn(
        self,
        detector: Detector,
        average: AveragedModel,
        optimizer: AdamW,
        schedule: LambdaLR,
        views: DataLoader[View],
    ) -> float:
        detector.train()
        losses = []

        for pictures, labels in views:
            with torch.autocast(self._device.type, dtype=torch.bfloat16, enabled=self._device.type == "cuda"):
                loss = detector.loss(
                    pictures.to(self._device),
                    [{name: part.to(self._device) for name, part in label.items()} for label in labels],
                )

            optimizer.zero_grad()
            torch.autograd.backward(loss)
            nn.utils.clip_grad_norm_(detector.parameters(), self._learning.longest_step)
            optimizer.step()
            schedule.step()
            average.update_parameters(detector)
            losses.append(loss.item())

        return math.fsum(losses) / len(losses)

    def _share_of_rate(self, step: int, steps: int) -> float:
        warm = min(1.0, (step + 1) / (self._learning.warmup_steps + 1))
        lowest = self._learning.last_rate_share
        return warm * (lowest + (1 - lowest) * (1 + math.cos(math.pi * min(step / steps, 1))) / 2)

    def _blend(self, average: torch.Tensor, current: torch.Tensor, count: torch.Tensor | int) -> torch.Tensor:
        keep = min(self._learning.average, (1 + int(count)) / (self._learning.soft_start + int(count)))
        return average * keep + current * (1 - keep)


def _resume(state: Path, parts: dict[str, _Kept], device: torch.device) -> _Progress:
    if not state.exists():
        return _Progress()

    kept = torch.load(state, map_location=device, weights_only=True)

    for name, part in parts.items():
        part.load_state_dict(kept[name])

    return _Progress(**kept["progress"])


def _save(file: Path, content: object) -> None:
    fresh = file.with_suffix(".new")
    torch.save(content, fresh)
    fresh.replace(file)
